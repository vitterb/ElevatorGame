using ElevatorAction.Business;

namespace ElevatorAction.Api;

public sealed class AccountApi(IAccountRepository accounts, ILevelRepository levels)
{
    public GameApi Register(string username, string password) =>
        CreateGame(username, accounts.Register(username, password));

    public GameApi SignIn(string username, string password) =>
        CreateGame(username, accounts.SignIn(username, password));

    private GameApi CreateGame(string username, IProgressRepository progress) =>
        new(new GameService(levels, progress, username.Equals("CHEATER", StringComparison.OrdinalIgnoreCase)));
}
