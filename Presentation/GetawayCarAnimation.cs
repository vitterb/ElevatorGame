using ElevatorAction.Business;

namespace ElevatorAction.Presentation;

public readonly record struct GetawayCarFrame(int Row, int Column);

public static class GetawayCarAnimation
{
    public static GetawayCarFrame Frame(float? elapsed)
    {
        if (elapsed is null)
            return new GetawayCarFrame(0, 0);
        if (elapsed < 0.15f)
            return new GetawayCarFrame(1, 1);
        if (elapsed < 0.6f)
            return new GetawayCarFrame(1, 2);
        if (elapsed < GameRules.GetawayEntryDuration)
            return new GetawayCarFrame(1, 3);
        if (elapsed < GameRules.GetawayEntryDuration + 0.15f)
            return new GetawayCarFrame(0, 1);
        var drivingTime = elapsed.Value - GameRules.GetawayEntryDuration - 0.15f;
        return new GetawayCarFrame(2, 1 + (int)(drivingTime * 8f) % 3);
    }
}
