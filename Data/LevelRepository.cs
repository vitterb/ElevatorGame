using ElevatorAction.Business;

namespace ElevatorAction.Data;

public sealed class LevelRepository : ILevelRepository
{
    private static readonly (float Lower, float Upper)[] LeftRoutes =
    {
        (110f, 230f), (230f, 110f), (180f, 300f), (300f, 180f)
    };
    private static readonly (float Lower, float Upper)[] RightRoutes =
    {
        (680f, 800f), (800f, 680f), (730f, 850f), (850f, 730f)
    };
    private static readonly float[] EntrancePositions = { 80f, 350f, 400f, 430f, 560f, 590f, 640f, 900f };
    private static readonly float[] ShaftPositions = { 335f, GameRules.ElevatorX, 645f };
    private static readonly float[] LightPositions = { 110f, 285f, 410f, 635f, 810f };
    private static readonly float[] WallPositions = { 400f, 440f, 520f, 560f };

    public LevelDefinition Load() => Load(1);

    public LevelDefinition Load(int levelNumber)
    {
        if (levelNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(levelNumber));
        var floorCount = (int)Math.Min(GameRules.MaximumFloors, 10L + (levelNumber - 1L) * 5L);
        var guardCount = (int)Math.Min((floorCount - 2L) * 4L, 4L + (levelNumber - 1L) * 2L);
        var objectiveCount = 4 + (floorCount - 10) / 10;
        var random = new Random(unchecked(levelNumber * 16777619));
        var sectionCount = (floorCount + GameRules.ElevatorSectionFloors - 1) / GameRules.ElevatorSectionFloors;
        var elevators = Enumerable.Range(0, sectionCount)
            .Select(section =>
            {
                var bottom = section * GameRules.ElevatorSectionFloors;
                var top = Math.Min(bottom + GameRules.ElevatorSectionFloors - 1, floorCount - 1);
                var x = sectionCount == 1 ? GameRules.ElevatorX : ShaftPositions[section % ShaftPositions.Length];
                return new ElevatorDefinition(bottom, top, top, x);
            }).ToList();
        for (var section = 0; section < sectionCount && levelNumber >= 2; section++)
        {
            var primary = elevators[section];
            var length = primary.TopFloor - primary.BottomFloor + 1;
            if (length < 4)
                continue;
            var baseIndex = Array.IndexOf(ShaftPositions, primary.X);
            var side = 1 + (levelNumber % 2 + section) % 2;
            var startOffsetCount = Math.Min(3, length - 3);
            var start = primary.BottomFloor + 1 + (levelNumber % startOffsetCount + section) % startOffsetCount;
            var end = primary.TopFloor - 1;
            elevators.Add(new ElevatorDefinition(start, end, end,
                ShaftPositions[(baseIndex + side) % ShaftPositions.Length]));
            if (levelNumber >= 3 && length >= 8)
            {
                var otherStart = Math.Max(start, primary.BottomFloor + length / 2);
                elevators.Add(new ElevatorDefinition(otherStart, end, end,
                    ShaftPositions[(baseIndex + (3 - side)) % ShaftPositions.Length]));
            }
        }
        var escalators = new List<EscalatorDefinition>();
        for (var floor = 0; floor < floorCount - 1; floor++)
        {
            var firstSide = random.Next(2);
            var routeCount = random.Next(3) == 0 ? 2 : 1;
            var landings = escalators.Where(escalator => escalator.LowerFloor == floor - 1)
                .Select(escalator => escalator.UpperX).ToList();
            for (var route = 0; route < routeCount; route++)
            {
                var choices = (firstSide + route) % 2 == 0 ? LeftRoutes : RightRoutes;
                var available = choices.Where(choice => landings.All(landing =>
                    Math.Abs(choice.Lower - landing) >= GameRules.EscalatorLandingSeparation)).ToArray();
                if (available.Length == 0)
                    throw new InvalidOperationException("No sufficiently spaced escalator route is available.");
                var choice = available[random.Next(available.Length)];
                escalators.Add(new EscalatorDefinition(floor, choice.Lower, choice.Upper));
                landings.Add(choice.Lower);
            }
        }
        // Keep the original random sequence and upper-floor escalator layouts for existing level seeds.
        escalators.RemoveAll(escalator => escalator.LowerFloor == 0);

        var wallCandidates = new List<(WallDefinition Wall, float[] DoorPositions)>();
        if (levelNumber >= 4 && levelNumber % 4 == 0)
        {
            for (var floor = 1; floor < floorCount - 1; floor++)
            {
                var cars = elevators.Where(car => floor >= car.BottomFloor && floor <= car.TopFloor).ToArray();
                if (cars.Length != 1)
                    continue;
                var routes = escalators.Where(escalator => escalator.LowerFloor == floor - 1).ToArray();
                foreach (var x in WallPositions)
                {
                    if (Math.Abs(cars[0].X - x) <
                            GameRules.ElevatorCallRadius + GameRules.WallHalfWidth + GameRules.CharacterWallRadius ||
                        !routes.Any(route => route.LowerX < x - 60f && route.UpperX < x - 60f) ||
                        !routes.Any(route => route.LowerX > x + 60f && route.UpperX > x + 60f))
                        continue;
                    var positions = EntrancePositions.Where(position =>
                        ClearOfShaftsAndWall(elevators, floor, position, x)).ToArray();
                    var possibleDoors = positions.Where(door =>
                        Math.Abs(door - x) >= 60f && (door - x) * (cars[0].X - x) < 0f &&
                        positions.Count(position => Math.Abs(position - door) >= 80f) >= 4).ToArray();
                    if (possibleDoors.Length > 0)
                        wallCandidates.Add((new WallDefinition(floor, x), possibleDoors));
                }
            }
        }
        var selectedWall = wallCandidates.Count > 0
            ? wallCandidates[random.Next(wallCandidates.Count)]
            : ((WallDefinition Wall, float[] DoorPositions)?)null;
        var walls = selectedWall is { } selected ? new[] { selected.Wall } : Array.Empty<WallDefinition>();
        var doorFloors = ChooseFloors(floorCount, objectiveCount, random).ToArray();
        if (selectedWall is { } wallWithDoor && !doorFloors.Contains(wallWithDoor.Wall.Floor))
        {
            var nearest = Enumerable.Range(0, doorFloors.Length)
                .MinBy(index => Math.Abs(doorFloors[index] - wallWithDoor.Wall.Floor));
            doorFloors[nearest] = wallWithDoor.Wall.Floor;
        }
        var doors = doorFloors
            .Select(floor =>
            {
                var positions = selectedWall is { } wall && floor == wall.Wall.Floor
                    ? wall.DoorPositions
                    : EntrancePositions.Where(x => ClearOfShafts(elevators, floor, x)).ToArray();
                return new DoorDefinition(floor, positions[random.Next(positions.Length)]);
            })
            .ToArray();
        var enemies = new List<EnemyDefinition>();
        var remaining = guardCount;
        // Keep one in every four generated entrances unsealable, consistently for each level.
        var guardIndex = 0;
        while (remaining > 0)
        {
            var count = Math.Min(remaining, floorCount - 2);
            foreach (var floor in ChooseFloors(floorCount, count, random))
            {
                var positions = EntrancePositions.Where(x =>
                    ClearOfShafts(elevators, floor, x) &&
                    walls.All(wall => wall.Floor != floor ||
                        Math.Abs(wall.X - x) >= GameRules.WallHalfWidth + GameRules.CharacterWallRadius) &&
                    doors.All(door => door.Floor != floor || Math.Abs(door.X - x) >= 80f) &&
                    enemies.All(enemy => enemy.Floor != floor || Math.Abs(enemy.StartX - x) >= 30f)).ToArray();
                enemies.Add(new EnemyDefinition(floor, 48f, 912f, positions[random.Next(positions.Length)],
                    CanSealEntrance: guardIndex++ % 4 != 0));
            }
            remaining -= count;
        }
        var lights = Enumerable.Range(0, floorCount)
            .SelectMany(floor => Enumerable.Range(0, 5)
                .Select(index =>
                {
                    var x = LightPositions[index] + random.Next(-15, 16);
                    var candidates = elevators
                        .Where(car => floor >= car.BottomFloor && floor <= car.TopFloor)
                        .SelectMany(car => new[] { car.X - 55f, car.X + 55f })
                        .Append(x)
                        .Concat(new[] { 110f, 810f })
                        .Where(candidate => candidate >= 48f && candidate <= 912f &&
                                            ClearOfShafts(elevators, floor, candidate) &&
                                            walls.All(wall => wall.Floor != floor || Math.Abs(wall.X - candidate) >= 24f));
                    x = (int)candidates.MinBy(candidate => Math.Abs(candidate - x));
                    return new LightDefinition(floor, x,
                        floor > 0 && (index == 1 || index == 3) ? LightKind.Chandelier : LightKind.Lamp);
                }))
            .ToArray();

        return new LevelDefinition(doors, enemies, lights, escalators)
        {
            FloorCount = floorCount,
            RequiredIntel = objectiveCount,
            Elevators = elevators,
            Walls = walls,
            PlayerStart = new PlayerStartDefinition(floorCount - 1, 100f, true)
        };
    }

    private static bool ClearOfShafts(IEnumerable<ElevatorDefinition> elevators, int floor, float x) =>
        elevators.All(car => floor < car.BottomFloor || floor > car.TopFloor || Math.Abs(x - car.X) >= 55f);

    private static bool ClearOfShaftsAndWall(IEnumerable<ElevatorDefinition> elevators, int floor, float x, float wallX) =>
        ClearOfShafts(elevators, floor, x) &&
        Math.Abs(x - wallX) >= GameRules.WallHalfWidth + GameRules.CharacterWallRadius;

    private static IEnumerable<int> ChooseFloors(int floorCount, int count, Random random)
    {
        var available = floorCount - 2;
        for (var index = 0; index < count; index++)
        {
            var start = 1 + index * available / count;
            var end = 1 + (index + 1) * available / count;
            yield return random.Next(start, end);
        }
    }
}
