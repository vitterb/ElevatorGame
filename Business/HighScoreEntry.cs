namespace ElevatorAction.Business;

public sealed record HighScoreEntry(string PlayerName, int Score, int LevelNumber, string RunId = "");

public interface IHighScoreRepository
{
    IReadOnlyList<HighScoreEntry> LoadHighScores();
    void RecordHighScore(HighScoreEntry entry);
}
