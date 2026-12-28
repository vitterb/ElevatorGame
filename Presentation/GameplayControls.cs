using ElevatorAction.Business;
using Microsoft.Xna.Framework.Input;

namespace ElevatorAction.Presentation;

public static class GameplayControls
{
    public static GameInput Read(KeyboardState keyboard, KeyboardState previous)
    {
        bool Pressed(Keys key) => keyboard.IsKeyDown(key) && !previous.IsKeyDown(key);

        var horizontal = 0;
        if (keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.A))
            horizontal--;
        if (keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.D))
            horizontal++;

        // AltGr can report LeftControl together with RightAlt.
        var crouchControl = keyboard.IsKeyDown(Keys.RightControl) ||
            (keyboard.IsKeyDown(Keys.LeftControl) && !keyboard.IsKeyDown(Keys.RightAlt));
        return new GameInput(
            horizontal,
            keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.W),
            keyboard.IsKeyDown(Keys.Down) || keyboard.IsKeyDown(Keys.S),
            Pressed(Keys.Space),
            keyboard.IsKeyDown(Keys.C) || crouchControl,
            Pressed(Keys.LeftAlt) || Pressed(Keys.RightAlt),
            Pressed(Keys.E),
            Pressed(Keys.F));
    }
}
