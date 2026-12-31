namespace ElevatorAction.Presentation;

public enum TitleAction
{
    None,
    NewGame,
    Continue,
    Resume,
    LevelSelect,
    PlaySelectedLevel,
    HighScores,
    Credits,
    LogOut,
    Exit
}

public readonly record struct TitleSelection(TitleAction Action, int LevelNumber = 0);

public sealed class TitleMenu
{
    private static readonly TitleAction[] InitialOptions =
        { TitleAction.NewGame, TitleAction.LevelSelect, TitleAction.HighScores, TitleAction.Credits, TitleAction.LogOut, TitleAction.Exit };
    private static readonly TitleAction[] SavedOptions =
        { TitleAction.Continue, TitleAction.NewGame, TitleAction.LevelSelect, TitleAction.HighScores, TitleAction.Credits, TitleAction.LogOut, TitleAction.Exit };
    private static readonly TitleAction[] ResumeOptions =
        { TitleAction.Resume, TitleAction.NewGame, TitleAction.LevelSelect, TitleAction.HighScores, TitleAction.Credits, TitleAction.LogOut, TitleAction.Exit };

    public bool CanResume { get; private set; }
    public bool HasSavedRun { get; private set; }
    public bool IsLevelSelect { get; private set; }
    public bool IsShowingHighScores { get; private set; }
    public int SelectedOption { get; private set; }
    public int SelectedLevelIndex { get; private set; }
    public IReadOnlyList<TitleAction> Options => CanResume ? ResumeOptions : HasSavedRun ? SavedOptions : InitialOptions;

    public void Show(bool canResume, bool hasSavedRun = false)
    {
        CanResume = canResume;
        HasSavedRun = hasSavedRun;
        IsLevelSelect = false;
        IsShowingHighScores = false;
        SelectedOption = 0;
        SelectedLevelIndex = 0;
    }

    public void ShowHighScores() => IsShowingHighScores = true;

    public void Move(int direction, IReadOnlyList<int> selectableLevels)
    {
        if (IsShowingHighScores)
            return;
        if (IsLevelSelect)
        {
            if (selectableLevels.Count > 0)
                SelectedLevelIndex = (int)Math.Clamp((long)SelectedLevelIndex + direction, 0, selectableLevels.Count - 1);
        }
        else
            SelectedOption = Math.Clamp(SelectedOption + Math.Sign(direction), 0, Options.Count - 1);
    }

    public TitleSelection Confirm(IReadOnlyList<int> selectableLevels, bool startAtFirstLevel = false)
    {
        if (IsLevelSelect)
            return selectableLevels.Count == 0
                ? new TitleSelection(TitleAction.None)
                : new TitleSelection(TitleAction.PlaySelectedLevel, selectableLevels[SelectedLevelIndex]);
        var option = Options[SelectedOption];
        if (option == TitleAction.LevelSelect)
        {
            IsLevelSelect = true;
            SelectedLevelIndex = startAtFirstLevel ? 0 : Math.Max(0, selectableLevels.Count - 1);
            return new TitleSelection(TitleAction.None);
        }
        return new TitleSelection(option);
    }

    public bool Back()
    {
        if (IsShowingHighScores)
        {
            IsShowingHighScores = false;
            return true;
        }
        if (!IsLevelSelect)
            return false;
        IsLevelSelect = false;
        return true;
    }
}
