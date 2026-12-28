namespace ElevatorAction.Presentation;

public enum MusicMode
{
    None,
    Title,
    Level,
    LowLives
}

public static class BackgroundMusic
{
    public static float TitleVolume(bool showCredits) => showCredits ? 0.2f : 0.5f;

    public static MusicMode Select(bool showTitle, int lives, bool won, bool lost, bool getaway)
    {
        if (showTitle)
            return MusicMode.Title;
        if (won || lost || lives <= 0 || getaway)
            return MusicMode.None;
        return lives == 1 ? MusicMode.LowLives : MusicMode.Level;
    }
}
