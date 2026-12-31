using ElevatorAction.Business;

namespace ElevatorAction.Api;

public sealed class GameApi(GameService service)
{
    public GameState State => service.State;
    public IReadOnlyList<int> CompletedLevels => service.CompletedLevels;
    public IReadOnlyList<int> SelectableLevels => service.SelectableLevels;
    public bool HasCheatLevelAccess => service.HasCheatLevelAccess;
    public RunCheckpoint? SavedCheckpoint => service.SavedCheckpoint;
    public IReadOnlyList<HighScoreEntry> HighScores => State.HighScores;

    public void Update(GameInput input, float delta) => service.Update(input, delta);

    public void Reset() => service.Reset();
    public void NextLevel() => service.NextLevel();
    public void StartCompletedLevel(int levelNumber) => service.StartCompletedLevel(levelNumber);
    public void StartSelectedLevel(int levelNumber) => service.StartSelectedLevel(levelNumber);
    public void ContinueSavedRun() => service.ContinueSavedRun();
    public void RetryProgressSave() => service.RetryProgressSave();
    public void RefreshHighScores() => service.RefreshHighScores();
}
