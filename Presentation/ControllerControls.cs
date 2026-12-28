using Microsoft.Xna.Framework.Input;

namespace ElevatorAction.Presentation;

public readonly record struct ControllerMenuInput(
    bool Confirm, bool Back, bool Pause, int Horizontal, int Vertical, int Page);

public static class ControllerControls
{
    private const float StickThreshold = 0.4f;

    public static bool Left(GamePadState state) =>
        state.DPad.Left == ButtonState.Pressed || state.ThumbSticks.Left.X <= -StickThreshold;

    public static bool Right(GamePadState state) =>
        state.DPad.Right == ButtonState.Pressed || state.ThumbSticks.Left.X >= StickThreshold;

    public static bool Up(GamePadState state) =>
        state.DPad.Up == ButtonState.Pressed || state.ThumbSticks.Left.Y >= StickThreshold;

    public static bool Down(GamePadState state) =>
        state.DPad.Down == ButtonState.Pressed || state.ThumbSticks.Left.Y <= -StickThreshold;

    public static bool Pressed(GamePadState state, GamePadState previous, Buttons button) =>
        state.IsButtonDown(button) && !previous.IsButtonDown(button);

    public static ControllerMenuInput ReadMenu(GamePadState state, GamePadState previous)
    {
        var horizontal = (Right(state) ? 1 : 0) - (Left(state) ? 1 : 0);
        var previousHorizontal = (Right(previous) ? 1 : 0) - (Left(previous) ? 1 : 0);
        var vertical = (Down(state) ? 1 : 0) - (Up(state) ? 1 : 0);
        var previousVertical = (Down(previous) ? 1 : 0) - (Up(previous) ? 1 : 0);
        return new ControllerMenuInput(
            Pressed(state, previous, Buttons.A),
            Pressed(state, previous, Buttons.B),
            Pressed(state, previous, Buttons.Start),
            horizontal != previousHorizontal ? horizontal : 0,
            vertical != previousVertical ? vertical : 0,
            (Pressed(state, previous, Buttons.RightShoulder) ? 1 : 0) -
            (Pressed(state, previous, Buttons.LeftShoulder) ? 1 : 0));
    }
}
