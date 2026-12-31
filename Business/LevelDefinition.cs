namespace ElevatorAction.Business;

public readonly record struct DoorDefinition(int Floor, float X);
public readonly record struct EnemyDefinition(int Floor, float Left, float Right, float StartX,
    bool CanUseElevator = true, bool CanSealEntrance = true);
public readonly record struct LightDefinition(int Floor, float X, LightKind Kind = LightKind.Lamp);
public readonly record struct EscalatorDefinition(int LowerFloor, float LowerX, float UpperX);
public readonly record struct ElevatorDefinition(int BottomFloor, int TopFloor, int StartFloor, float X = GameRules.ElevatorX);
public readonly record struct WallDefinition(int Floor, float X);
public readonly record struct PlayerStartDefinition(int Floor, float X, bool ParachuteArrival = false);

public sealed record LevelDefinition(
    IReadOnlyList<DoorDefinition> Doors,
    IReadOnlyList<EnemyDefinition> Enemies,
    IReadOnlyList<LightDefinition> Lights,
    IReadOnlyList<EscalatorDefinition> Escalators)
{
    public PlayerStartDefinition PlayerStart { get; init; } = new(0, 100f);
    public int FloorCount { get; init; } = GameRules.FloorCount;
    public float? TimeLimitSeconds { get; init; }
    public int RequiredIntel { get; init; } = GameRules.RequiredIntel;
    public IReadOnlyList<ElevatorDefinition> Elevators { get; init; } = Array.Empty<ElevatorDefinition>();
    public IReadOnlyList<WallDefinition> Walls { get; init; } = Array.Empty<WallDefinition>();
}

public interface ILevelRepository
{
    LevelDefinition Load();
    LevelDefinition Load(int levelNumber) => Load();
}
