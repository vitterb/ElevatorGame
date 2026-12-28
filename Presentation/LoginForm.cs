namespace ElevatorAction.Presentation;

public sealed class LoginForm
{
    public bool Registering { get; private set; }
    public int SelectedField { get; private set; }
    public string Username { get; private set; } = "";
    public string Password { get; private set; } = "";
    public string Confirmation { get; private set; } = "";
    public string Message { get; private set; } = "";

    public void ToggleMode()
    {
        Registering = !Registering;
        SelectedField = 0;
        ClearPasswords();
        Message = "";
    }

    public void Move(int direction)
    {
        var count = Registering ? 3 : 2;
        SelectedField = (SelectedField + Math.Sign(direction) + count) % count;
    }

    public void Type(char character)
    {
        if (SelectedField == 0)
        {
            if (Username.Length < 16 && char.IsAsciiLetterOrDigit(character))
                Username += char.ToUpperInvariant(character);
        }
        else if (character >= 32 && character <= 126)
        {
            if (SelectedField == 1 && Password.Length < 64)
                Password += character;
            else if (SelectedField == 2 && Confirmation.Length < 64)
                Confirmation += character;
        }
        Message = "";
    }

    public void Backspace()
    {
        if (SelectedField == 0 && Username.Length > 0)
            Username = Username[..^1];
        else if (SelectedField == 1 && Password.Length > 0)
            Password = Password[..^1];
        else if (SelectedField == 2 && Confirmation.Length > 0)
            Confirmation = Confirmation[..^1];
        Message = "";
    }

    public void ClearPasswords()
    {
        Password = "";
        Confirmation = "";
    }

    public void ShowError(string message) => Message = message;

    public void Reset()
    {
        Registering = false;
        SelectedField = 0;
        Username = "";
        ClearPasswords();
        Message = "";
    }
}
