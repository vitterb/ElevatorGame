using ElevatorAction.Business;

namespace ElevatorAction.Presentation;

public enum CharacterPose
{
    Standing,
    Crouching,
    Jumping,
    Defeated
}

public readonly record struct CharacterFrame(int Row, int Column, CharacterPose Pose);

public static class CharacterAnimation
{
    public const int StandingHeight = 58;
    private const float ShotDuration = 0.18f;
    private const float DefeatFramesPerSecond = 12f;

    public static CharacterFrame Player(GameState state)
    {
        var firing = state.LastPlayerShotAt is float lastShot &&
                     state.AnimationTime - lastShot < ShotDuration;
        if (state.JumpHeight > 0f || state.IsFallingInElevatorShaft)
            return new CharacterFrame(3, 3 + Loop(state.AnimationTime, 3f, 2), CharacterPose.Jumping);
        if (state.Crouching)
            return firing
                ? new CharacterFrame(4, 2 + Loop(state.AnimationTime, 10f, 2), CharacterPose.Crouching)
                : new CharacterFrame(4, state.Moving ? Loop(state.AnimationTime, 6f, 2) : 0, CharacterPose.Crouching);
        if (firing)
            return new CharacterFrame(4, 4 + Loop(state.AnimationTime, 10f, 2), CharacterPose.Standing);
        return state.Moving
            ? new CharacterFrame(2, Loop(state.AnimationTime, 10f, 8), CharacterPose.Standing)
            : new CharacterFrame(0, Loop(state.AnimationTime, 3f, 8), CharacterPose.Standing);
    }

    public static CharacterFrame? Guard(Enemy enemy, float time)
    {
        if (enemy.Defeated)
        {
            var defeatedAt = enemy.DefeatedAt
                ?? throw new InvalidOperationException("A defeated guard must have a defeat time.");
            var frame = (int)((time - defeatedAt) * DefeatFramesPerSecond);
            return frame < 8 ? new CharacterFrame(5, Math.Max(0, frame), CharacterPose.Defeated) : null;
        }

        if (enemy.IsFallingInElevatorShaft)
            return new CharacterFrame(3, 5, CharacterPose.Standing);
        if (enemy.IsCrouching)
            return enemy.LastShotAt is float crouchedShot && time - crouchedShot < ShotDuration
                ? new CharacterFrame(4, time - crouchedShot < 0.07f ? 3 : 2, CharacterPose.Crouching)
                : new CharacterFrame(4, 0, CharacterPose.Crouching);
        if (enemy.LastShotAt is float lastShot && time - lastShot < ShotDuration)
            return new CharacterFrame(4, time - lastShot < 0.07f ? 5 : 4, CharacterPose.Standing);
        return enemy.Moving
            ? new CharacterFrame(1, Loop(time + enemy.StartX / 480f, 8f, 8), CharacterPose.Standing)
            : new CharacterFrame(0, Loop(time + enemy.StartX / 480f, 3f, 8), CharacterPose.Standing);
    }

    private static int Loop(float time, float framesPerSecond, int frameCount) =>
        (int)(time * framesPerSecond) % frameCount;
}
