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
            }).ToArray();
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

        var doors = ChooseFloors(floorCount, objectiveCount, random)
            .Select(floor =>
            {
                var shaftX = elevators[floor / GameRules.ElevatorSectionFloors].X;
                var positions = EntrancePositions.Where(x => Math.Abs(x - shaftX) >= 55f).ToArray();
                return new DoorDefinition(floor, positions[random.Next(positions.Length)]);
            })
            .ToArray();
        var enemies = new List<EnemyDefinition>();
        var remaining = guardCount;
        while (remaining > 0)
        {
            var count = Math.Min(remaining, floorCount - 2);
            foreach (var floor in ChooseFloors(floorCount, count, random))
            {
                var positions = EntrancePositions.Where(x =>
                    Math.Abs(x - elevators[floor / GameRules.ElevatorSectionFloors].X) >= 55f &&
                    doors.All(door => door.Floor != floor || Math.Abs(door.X - x) >= 80f) &&
                    enemies.All(enemy => enemy.Floor != floor || Math.Abs(enemy.StartX - x) >= 30f)).ToArray();
                enemies.Add(new EnemyDefinition(floor, 48f, 912f, positions[random.Next(positions.Length)]));
            }
            remaining -= count;
        }
        var lights = Enumerable.Range(0, floorCount)
            .SelectMany(floor => Enumerable.Range(0, 5)
                .Select(index =>
                {
                    var x = LightPositions[index] + random.Next(-15, 16);
                    var shaftX = elevators[floor / GameRules.ElevatorSectionFloors].X;
                    if (Math.Abs(x - shaftX) < 55f)
                        x = (int)(shaftX + (x < shaftX ? -55f : 55f));
                    return new LightDefinition(floor, x,
                        floor > 0 && (index == 1 || index == 3) ? LightKind.Chandelier : LightKind.Lamp);
                }))
            .ToArray();

        return new LevelDefinition(doors, enemies, lights, escalators)
        {
            FloorCount = floorCount,
            RequiredIntel = objectiveCount,
            Elevators = elevators,
            PlayerStart = new PlayerStartDefinition(floorCount - 1, 100f, true)
        };
    }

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
