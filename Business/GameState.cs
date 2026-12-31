namespace ElevatorAction.Business;

public static class GameRules
{
    public const int ScreenWidth = 960;
    public const int ScreenHeight = 540;
    public const int FloorCount = 5;
    public const int MaximumFloors = 100;
    public const int ElevatorSectionFloors = 20;
    public const int MaximumElevatorsPerFloor = 3;
    public const float ElevatorCallRadius = 60f;
    public const float WallHalfWidth = 10f;
    public const float CharacterWallRadius = 12f;
    public const float FloorSpacing = 88f;
    public const float GroundY = 466f;
    public const float ElevatorX = 496f;
    public const float ElevatorSpeed = 1.65f;
    public const float ElevatorRoofHeight = 68f;
    public const float EscalatorSpeed = 0.5f;
    public const float EscalatorEntranceRadius = 18f;
    public const float EscalatorLandingSeparation = 100f;
    public const int RequiredIntel = 4;
    public const int IntelScore = 100;
    public const int SealedEntranceScore = 100;
    public const int LevelCompletionScore = 1000;
    public const int TimeBonusPerSecond = 10;
    public const int LifeEfficiencyBonus = 250;
    public const int LevelTimeLimitPerFloorSeconds = 15;
    public const float StandingShotHeight = 30f;
    public const float CrouchingShotHeight = 13f;
    public const float CrouchingHeight = 24f;
    public const float StandingHeight = 52f;
    public const float JumpingHeight = 35f;
    public const float CeilingHeight = FloorSpacing - 12f;
    public const float MaxJumpHeight = CeilingHeight - JumpingHeight;
    public const float GuardContactHeight = 38f;
    public const float JumpShotHeight = 20f;
    public const float LightHeight = 65f;
    public const float BlindRadius = 175f;
    public const float BlindDuration = 4f;
    public const float RespawnDelay = 15f;
    public const float SpawnSafetyRadius = 175f;
    public const float SpawnInteractionRadius = 32f;
    public const float SpawnEscalatorClearance = 20f;
    public const float RespawnPointInteractionRadius = 55f;
    public const float GuardLowShotWindup = 0.4f;
    public const float GuardLowShotRecovery = 0.2f;
    public const int EscalatorTripsPerElevatorTrip = 24;
    public const float ParachuteDescentDuration = 2.4f;
    public const float RoofEntryDuration = 1f;
    public const float IntroCameraDuration = 0.75f;
    public const float IntroDuration = ParachuteDescentDuration + RoofEntryDuration + IntroCameraDuration;
    public const float GetawayEntryDuration = 0.8f;
    public const float GetawayDuration = 2.8f;

    public static float RespawnDelayForLevel(int levelNumber) =>
        2f + (RespawnDelay - 2f) / (1f + (levelNumber - 1) / 25f);
    public static float LevelTimeLimit(int floorCount) =>
        checked(floorCount * LevelTimeLimitPerFloorSeconds);
    public static double LowShotProbability(int levelNumber) =>
        0.05 + 0.4 * (Math.Clamp(levelNumber, 1, 50) - 1) / 49.0;
    public static float FloorY(float floor) => GroundY - floor * FloorSpacing;
    public static float RoofY(int floorCount) => FloorY(floorCount - 1) - CeilingHeight - 2f;
    public static float ElevatorShaftTopY(int floorCount) =>
        FloorY(floorCount - 1) - ElevatorRoofHeight - 3f;
}

public readonly record struct GameInput(
    int Horizontal, bool Up, bool Down, bool Fire, bool Crouch, bool Jump = false, bool Interact = false,
    bool ActivateRespawnPoint = false);

public enum ShotOwner
{
    Player,
    Enemy
}

public enum LightKind
{
    Lamp,
    Chandelier
}

public enum GameOverReason
{
    OutOfLives,
    OutOfTime
}

public sealed class GameState
{
    internal List<Door> MutableDoors { get; } = new();
    internal List<Enemy> MutableEnemies { get; } = new();
    internal List<Shot> MutableShots { get; } = new();
    internal List<Light> MutableLights { get; } = new();
    internal List<SpawnPoint> MutableSpawnPoints { get; } = new();
    internal List<Escalator> MutableEscalators { get; } = new();
    internal List<ElevatorCar> MutableElevators { get; } = new();
    internal List<RespawnPoint> MutableRespawnPoints { get; } = new();
    internal List<WallDefinition> MutableWalls { get; } = new();

    public IReadOnlyList<Door> Doors => MutableDoors;
    public IReadOnlyList<Enemy> Enemies => MutableEnemies;
    public IReadOnlyList<Shot> Shots => MutableShots;
    public IReadOnlyList<Light> Lights => MutableLights;
    public IReadOnlyList<SpawnPoint> SpawnPoints => MutableSpawnPoints;
    public IReadOnlyList<Escalator> Escalators => MutableEscalators;
    public IReadOnlyList<ElevatorCar> Elevators => MutableElevators;
    public IReadOnlyList<RespawnPoint> RespawnPoints => MutableRespawnPoints;
    public IReadOnlyList<WallDefinition> Walls => MutableWalls;
    public RespawnPoint? ActiveRespawnPoint { get; internal set; }
    public float PlayerX { get; internal set; } = 100f;
    public float FloorPosition { get; internal set; }
    public ElevatorCar CurrentElevator => PlayerRoofElevator ?? ElevatorForFloor(FloorPosition, PlayerX);
    public float ElevatorFloorPosition => CurrentElevator.FloorPosition;
    internal ElevatorCar? PlayerRoofElevator { get; set; }
    internal ElevatorCar ElevatorForFloor(float floor, float x)
    {
        var index = Math.Clamp((int)MathF.Round(floor), 0, FloorCount - 1);
        return MutableElevators.Where(car => index >= car.BottomFloor && index <= car.TopFloor)
            .MinBy(car => Math.Abs(car.X - x))
            ?? throw new InvalidOperationException("Every floor must be served by an elevator.");
    }
    internal bool WallSeparates(float floor, float fromX, float toX)
    {
        var index = (int)MathF.Round(floor);
        return Math.Abs(floor - index) < 0.2f && MutableWalls.Any(wall => wall.Floor == index &&
            Math.Min(fromX, toX) <= wall.X + GameRules.WallHalfWidth &&
            Math.Max(fromX, toX) >= wall.X - GameRules.WallHalfWidth);
    }

    internal float LimitWallMovement(float floor, float fromX, float toX)
    {
        var index = (int)MathF.Round(floor);
        if (Math.Abs(floor - index) >= 0.05f)
            return toX;
        var clearance = GameRules.WallHalfWidth + GameRules.CharacterWallRadius;
        foreach (var wall in MutableWalls.Where(wall => wall.Floor == index))
        {
            if (fromX <= wall.X - clearance && toX > wall.X - clearance)
                toX = wall.X - clearance;
            else if (fromX >= wall.X + clearance && toX < wall.X + clearance)
                toX = wall.X + clearance;
        }
        return toX;
    }
    public float JumpHeight { get; internal set; }
    public float Invulnerability { get; internal set; }
    public float AnimationTime { get; internal set; }
    public float IntroElapsed { get; internal set; } = GameRules.IntroDuration;
    public bool IsIntroActive => IntroElapsed < GameRules.IntroDuration;
    public float? LastPlayerShotAt { get; internal set; }
    public int ShotsFiredThisUpdate { get; internal set; }
    public int EnemiesDefeatedThisUpdate { get; internal set; }
    public int IntelCollectedThisUpdate { get; internal set; }
    public bool AllIntelCollectedThisUpdate => IntelCollectedThisUpdate > 0 &&
        Intel - IntelCollectedThisUpdate < RequiredIntel && Intel >= RequiredIntel;
    public int Facing { get; internal set; } = 1;
    public bool Moving { get; internal set; }
    public bool Crouching { get; internal set; }
    public bool IsOnEscalator { get; internal set; }
    public bool IsOnElevatorRoof { get; internal set; }
    public bool IsFallingInElevatorShaft { get; internal set; }
    public int Intel { get; internal set; }
    public int RequiredIntel { get; internal set; } = GameRules.RequiredIntel;
    public int Score { get; internal set; }
    public float LevelTimeRemaining { get; internal set; }
    public GameOverReason? GameOverReason { get; internal set; }
    public int Lives { get; internal set; } = 3;
    public int LevelNumber { get; internal set; } = 1;
    public int FloorCount { get; internal set; } = GameRules.FloorCount;
    public float? GetawayElapsed { get; internal set; }
    public bool IsGetawayActive => GetawayElapsed.HasValue && !Won;
    public bool GetawayStartedThisUpdate { get; internal set; }
    public string? ProgressError { get; internal set; }
    public bool ProgressConflict { get; internal set; }
    public IReadOnlyList<HighScoreEntry> HighScores { get; internal set; } = Array.Empty<HighScoreEntry>();
    public string? HighScoreError { get; internal set; }
    public bool Won { get; internal set; }
    public bool Lost { get; internal set; }
}

public sealed class Door(int floor, float x)
{
    public int Floor { get; } = floor;
    public float X { get; } = x;
    public bool Collected { get; internal set; }
}

internal enum EnemyNavigation
{
    Patrol,
    SeekingEscalator,
    RidingEscalator,
    SeekingElevator,
    WaitingForElevator,
    Boarding,
    Riding,
    Exiting
}

public sealed class Escalator(int lowerFloor, float lowerX, float upperX)
{
    public int LowerFloor { get; } = lowerFloor;
    public float LowerX { get; } = lowerX;
    public float UpperX { get; } = upperX;

    public float XAt(float progress) => LowerX + (UpperX - LowerX) * progress;
}

public sealed class ElevatorCar(int bottomFloor, int topFloor, int startFloor, float x)
{
    public int BottomFloor { get; } = bottomFloor;
    public int TopFloor { get; } = topFloor;
    public int StartFloor { get; } = startFloor;
    public float X { get; } = x;
    public float FloorPosition { get; internal set; } = startFloor;
}

public sealed class RespawnPoint(int floor, float x, float respawnX)
{
    public int Floor { get; } = floor;
    public float X { get; } = x;
    public float RespawnX { get; } = respawnX;
}

public sealed class SpawnPoint(int floor, float x, bool canSeal)
{
    public int Floor { get; } = floor;
    public float X { get; } = x;
    public bool CanSeal { get; } = canSeal;
    public bool Closed { get; internal set; }
}

public sealed class Enemy(SpawnPoint spawnPoint, float left, float right, bool canUseElevator)
{
    public SpawnPoint SpawnPoint { get; } = spawnPoint;
    public int StartFloor => SpawnPoint.Floor;
    public int Floor => (int)Math.Round(FloorPosition);
    public float FloorPosition { get; internal set; } = spawnPoint.Floor;
    public float Left { get; } = left;
    public float Right { get; } = right;
    public float StartX => SpawnPoint.X;
    public bool CanUseElevator { get; } = canUseElevator;
    public float X { get; internal set; } = spawnPoint.X;
    public float Direction { get; internal set; } = 1f;
    public int Facing { get; internal set; } = 1;
    public float Speed { get; } = 62f;
    public bool Moving { get; internal set; }
    public float? LastShotAt { get; internal set; }
    public float? DefeatedAt { get; internal set; }
    public bool Defeated { get; internal set; }
    public bool IsRidingElevator => !Defeated && Navigation == EnemyNavigation.Riding;
    public bool IsOnEscalator => !Defeated && Navigation == EnemyNavigation.RidingEscalator;
    public bool IsCrouching => !Defeated && (LowShotWindupRemaining > 0f || LowShotRecoveryRemaining > 0f);
    public bool IsOnElevatorRoof { get; internal set; }
    internal ElevatorCar? RoofElevator { get; set; }
    internal ElevatorCar? FallingElevator { get; set; }
    internal ElevatorCar? TargetElevator { get; set; }
    public bool IsFallingInElevatorShaft { get; internal set; }
    internal float ShaftFallVelocity { get; set; }
    internal List<BlindEffect> BlindEffects { get; } = new();
    public float Blinded => BlindEffects.Count == 0 ? 0f : BlindEffects.Max(effect => effect.Remaining);
    internal float FireCooldown { get; set; } = 0.9f;
    internal bool PendingLowShot { get; set; }
    internal float LowShotWindupRemaining { get; set; }
    internal float LowShotRecoveryRemaining { get; set; }
    internal EnemyNavigation Navigation { get; set; }
    internal float PatrolRemaining { get; set; } = 2.5f + spawnPoint.Floor * 0.4f;
    internal float RespawnRemaining { get; set; }
    internal int DestinationFloor { get; set; }
    internal int ExitDirection { get; set; }
    internal long WaitingOrder { get; set; }
    internal int FloorDirection { get; set; } = 1;
    internal int EscalatorTripsSinceElevator { get; set; }
    internal Escalator? TargetEscalator { get; set; }
    internal float EscalatorProgress { get; set; }
}

internal sealed class BlindEffect(Light source, float remaining)
{
    public Light Source { get; } = source;
    public float Remaining { get; set; } = remaining;
}

public sealed class Light(int floor, float x, LightKind kind)
{
    public int Floor { get; } = floor;
    public float X { get; } = x;
    public LightKind Kind { get; } = kind;
    public bool Broken { get; internal set; }
    public float Flash { get; internal set; }
    public bool Falling { get; internal set; }
    public float FallHeight { get; internal set; } = GameRules.LightHeight;
    internal float FallVelocity { get; set; }
}

public sealed class Shot(float x, int floor, int direction, float height, ShotOwner owner)
{
    public float X { get; internal set; } = x;
    public int Floor { get; } = floor;
    public int Direction { get; } = direction;
    public float Height { get; } = height;
    public ShotOwner Owner { get; } = owner;
}
