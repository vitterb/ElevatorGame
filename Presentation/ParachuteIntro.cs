using ElevatorAction.Business;

namespace ElevatorAction.Presentation;

public readonly record struct ParachuteFrame(float X, float Y, float CameraOffset, bool ParachuteVisible);

public static class ParachuteIntro
{
    public const float CanopyOffset = 120f;
    private const float DropDistance = 125f;

    public static ParachuteFrame Frame(float elapsed, float startX, int floorCount)
    {
        var roofY = GameRules.RoofY(floorCount);
        var floorY = GameRules.FloorY(floorCount - 1);
        var cameraProgress = Math.Clamp(
            (elapsed - GameRules.ParachuteDescentDuration - GameRules.RoofEntryDuration) /
            GameRules.IntroCameraDuration, 0f, 1f);
        var startOffset = 320f - roofY;
        var cameraOffset = startOffset +
            (WorldCamera.Offset(floorY) - startOffset) * Smooth(cameraProgress);
        if (elapsed < GameRules.ParachuteDescentDuration)
        {
            var progress = Math.Clamp(elapsed / GameRules.ParachuteDescentDuration, 0f, 1f);
            var sway = MathF.Sin(elapsed * 3f) * 7f * (1f - progress);
            return new ParachuteFrame(startX + sway, roofY - DropDistance * (1f - Smooth(progress)),
                cameraOffset, true);
        }

        var entryProgress = Math.Clamp(
            (elapsed - GameRules.ParachuteDescentDuration) / GameRules.RoofEntryDuration, 0f, 1f);
        return new ParachuteFrame(startX, roofY + (floorY - roofY) * Smooth(entryProgress),
            cameraOffset, false);
    }

    private static float Smooth(float value) => value * value * (3f - 2f * value);
}

public static class WorldCamera
{
    public static float Offset(float playerFeetY) => GameRules.ScreenHeight / 2f - (playerFeetY - 26f);
}
