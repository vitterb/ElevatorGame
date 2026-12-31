using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ElevatorAction.Presentation;

public enum GameOverAction
{
    None,
    TryAgain,
    TitleMenu
}

public static class GameOverScreen
{
    private static readonly Rectangle TryAgainButton = new(48, 328, 366, 66);
    private static readonly Rectangle TitleButton = new(95, 414, 275, 37);

    public static GameOverAction Click(MouseState mouse, MouseState previous)
    {
        if (mouse.LeftButton != ButtonState.Pressed || previous.LeftButton != ButtonState.Released)
            return GameOverAction.None;
        if (TryAgainButton.Contains(mouse.Position))
            return GameOverAction.TryAgain;
        if (TitleButton.Contains(mouse.Position))
            return GameOverAction.TitleMenu;
        return GameOverAction.None;
    }
}
