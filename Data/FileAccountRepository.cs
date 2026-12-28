using System.Security.Cryptography;
using System.Text.Json;
using ElevatorAction.Business;

namespace ElevatorAction.Data;

public sealed class FileAccountRepository(string profilesPath) : IAccountRepository
{
    private const int Iterations = 600_000;
    private readonly string _profilesPath = Path.GetFullPath(profilesPath);

    public IProgressRepository Register(string username, string password)
    {
        var directory = ProfileDirectory(username);
        ValidatePassword(password);
        Directory.CreateDirectory(directory);
        var accountPath = Path.Combine(directory, "account.json");
        var progressPath = Path.Combine(directory, "progress.json");
        if (File.Exists(accountPath))
            throw new InvalidOperationException("ACCOUNT ALREADY EXISTS");
        if (File.Exists(progressPath))
            throw new InvalidOperationException("ACCOUNT DATA ALREADY EXISTS");
        var temporaryPath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        var created = false;
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                JsonSerializer.Serialize(stream, new AccountRecord(1, salt, hash));
                stream.Flush(true);
            }
            try
            {
                File.Move(temporaryPath, accountPath);
            }
            catch (IOException) when (File.Exists(accountPath))
            {
                throw new InvalidOperationException("ACCOUNT ALREADY EXISTS");
            }
        }
        finally
        {
            if (created)
                File.Delete(temporaryPath);
        }
        return new FileProgressRepository(progressPath);
    }

    public IProgressRepository SignIn(string username, string password)
    {
        var directory = ProfileDirectory(username);
        ValidatePassword(password);
        AccountRecord? account;
        try
        {
            using var stream = File.OpenRead(Path.Combine(directory, "account.json"));
            if (stream.Length > 4096)
                throw new InvalidDataException("Invalid account file.");
            try
            {
                account = JsonSerializer.Deserialize<AccountRecord>(stream);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("Invalid account file.", exception);
            }
        }
        catch (FileNotFoundException)
        {
            throw new InvalidOperationException("INVALID USERNAME OR PASSWORD");
        }
        catch (DirectoryNotFoundException)
        {
            throw new InvalidOperationException("INVALID USERNAME OR PASSWORD");
        }
        if (account is null || account.Version != 1 || account.Salt is not { Length: 16 } ||
            account.PasswordHash is not { Length: 32 })
            throw new InvalidDataException("Invalid account file.");
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, account.Salt, Iterations, HashAlgorithmName.SHA256, 32);
        if (!CryptographicOperations.FixedTimeEquals(hash, account.PasswordHash))
            throw new InvalidOperationException("INVALID USERNAME OR PASSWORD");
        return new FileProgressRepository(Path.Combine(directory, "progress.json"));
    }

    private string ProfileDirectory(string username)
    {
        if (username.Length is < 3 or > 16 || username.Any(character => !char.IsAsciiLetterOrDigit(character)))
            throw new ArgumentException("USERNAME NEEDS 3 TO 16 LETTERS OR DIGITS");
        return Path.Combine(_profilesPath, "p-" + username.ToUpperInvariant());
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length is < 8 or > 64 || password.Any(character => character < 32 || character > 126))
            throw new ArgumentException("PASSWORD NEEDS 8 TO 64 PRINTABLE CHARACTERS");
    }

    private sealed record AccountRecord(int Version, byte[] Salt, byte[] PasswordHash);
}
