using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Input;

namespace ElevatorAction.Presentation;

public enum LevelCompleteAction
{
    None,
    NextLevel,
    TitleMenu
}

public static class LevelCompleteScreen
{
    public static readonly Rectangle NextButton = new(48, 363, 366, 60);
    public static readonly Rectangle TitleButton = new(145, 430, 175, 35);

    public static string CaseHeading(int level) =>
        $"CASE {level.ToString("D2", CultureInfo.InvariantCulture)} CLOSED";

    public static string IntelCount(int collected, int required) =>
        string.Create(CultureInfo.InvariantCulture, $"{collected}/{required}");

    public static bool CanContinue(SoundState victoryState) => victoryState == SoundState.Stopped;

    public static LevelCompleteAction Click(MouseState mouse, MouseState previous)
    {
        if (mouse.LeftButton != ButtonState.Pressed || previous.LeftButton != ButtonState.Released)
            return LevelCompleteAction.None;
        if (NextButton.Contains(mouse.Position))
            return LevelCompleteAction.NextLevel;
        if (TitleButton.Contains(mouse.Position))
            return LevelCompleteAction.TitleMenu;
        return LevelCompleteAction.None;
    }
}
