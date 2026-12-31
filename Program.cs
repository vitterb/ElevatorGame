using ElevatorAction.Api;
using ElevatorAction.Business;
using ElevatorAction.Data;
using ElevatorAction.Presentation;

namespace ElevatorAction;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var profilesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ElevatorNightShift", "profiles");
        var highScoresPath = Path.Combine(Path.GetDirectoryName(profilesPath)!, "high-scores.json");
        var accounts = new AccountApi(new FileAccountRepository(profilesPath), new LevelRepository(),
            new FileHighScoreRepository(highScoresPath));
        using var game = new ElevatorGame(accounts);
        game.Run();
    }
}
