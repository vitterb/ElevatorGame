namespace ElevatorAction.Business;

public interface IAccountRepository
{
    IProgressRepository Register(string username, string password);
    IProgressRepository SignIn(string username, string password);
}
