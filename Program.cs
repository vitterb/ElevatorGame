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
        var accounts = new AccountApi(new FileAccountRepository(profilesPath), new LevelRepository());
        using var game = new ElevatorGame(accounts);
        game.Run();
    }
}
