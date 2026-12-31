using ElevatorAction.Business;
using Microsoft.Xna.Framework.Input;

namespace ElevatorAction.Presentation;

public static class GameplayControls
{
    public static GameInput Read(KeyboardState keyboard, KeyboardState previous,
        GamePadState controller = default, GamePadState previousController = default)
    {
        bool Pressed(Keys key) => keyboard.IsKeyDown(key) && !previous.IsKeyDown(key);

        var horizontal = 0;
        if (keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.A) || ControllerControls.Left(controller))
            horizontal--;
        if (keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.D) || ControllerControls.Right(controller))
            horizontal++;

        // AltGr can report LeftControl together with RightAlt.
        var crouchControl = keyboard.IsKeyDown(Keys.RightControl) ||
            (keyboard.IsKeyDown(Keys.LeftControl) && !keyboard.IsKeyDown(Keys.RightAlt));
        return new GameInput(
            horizontal,
            keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.W) || ControllerControls.Up(controller),
            keyboard.IsKeyDown(Keys.Down) || keyboard.IsKeyDown(Keys.S) || ControllerControls.Down(controller),
            Pressed(Keys.Space) || ControllerControls.Pressed(controller, previousController, Buttons.X),
            // A crouches and B jumps in gameplay; menus keep A-confirm and B-back.
            keyboard.IsKeyDown(Keys.C) || crouchControl || controller.IsButtonDown(Buttons.A),
            Pressed(Keys.LeftAlt) || Pressed(Keys.RightAlt) ||
                ControllerControls.Pressed(controller, previousController, Buttons.B),
            Pressed(Keys.E) || ControllerControls.Pressed(controller, previousController, Buttons.Y),
            Pressed(Keys.F) || ControllerControls.Pressed(controller, previousController, Buttons.RightShoulder));
    }
}
