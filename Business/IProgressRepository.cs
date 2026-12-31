namespace ElevatorAction.Business;

public sealed record RunCheckpoint(int LevelNumber, int Lives, int Score = 0);
public sealed record SavedProgress(
    IReadOnlyList<int> CompletedLevels,
    RunCheckpoint? Checkpoint,
    HighScoreEntry? PendingHighScore = null);

public sealed class ProgressConflictException() : IOException(
    "Progress was changed by another game. Sign in again to reload; unsaved progress will be discarded.");

public interface IProgressRepository
{
    SavedProgress LoadProgress();
    void SaveCheckpoint(RunCheckpoint? checkpoint);
    IReadOnlyList<int> RecordCompletedLevel(int levelNumber, RunCheckpoint? nextCheckpoint = null);
    void SaveGameOver(HighScoreEntry? pendingHighScore);
    void ClearPendingHighScore(string runId);
}
