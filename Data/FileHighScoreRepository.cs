using System.Text.Json;
using ElevatorAction.Business;

namespace ElevatorAction.Data;

public sealed class FileHighScoreRepository(string path) : IHighScoreRepository
{
    private const int MaximumEntries = 10;
    private readonly string _path = Path.GetFullPath(path);
    private readonly object _sync = new();

    public IReadOnlyList<HighScoreEntry> LoadHighScores()
    {
        lock (_sync)
            return ReadHighScores();
    }

    public void RecordHighScore(HighScoreEntry entry)
    {
        ValidateEntry(entry);
        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using var scoreLock = new FileStream(_path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            var existing = ReadHighScores();
            if (existing.Any(score => !string.IsNullOrEmpty(entry.RunId) && score.RunId == entry.RunId))
                return;
            var scores = existing
                .Append(entry)
                .OrderByDescending(score => score.Score)
                .ThenByDescending(score => score.LevelNumber)
                .ThenBy(score => score.PlayerName, StringComparer.OrdinalIgnoreCase)
                .Take(MaximumEntries)
                .ToArray();
            WriteHighScores(scores);
        }
    }

    private HighScoreEntry[] ReadHighScores()
    {
        try
        {
            using var stream = File.OpenRead(_path);
            if (stream.Length > 32_768)
                throw new InvalidDataException($"Invalid high scores in '{_path}'.");
            try
            {
                var scores = JsonSerializer.Deserialize<HighScoreEntry[]>(stream);
                if (scores is null || scores.Length > MaximumEntries || scores.Any(score => score is null))
                    throw new InvalidDataException($"Invalid high scores in '{_path}'.");
                foreach (var score in scores)
                    ValidateEntry(score);
                return scores;
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"Invalid high scores in '{_path}'.", exception);
            }
        }
        catch (FileNotFoundException)
        {
            return Array.Empty<HighScoreEntry>();
        }
        catch (DirectoryNotFoundException)
        {
            return Array.Empty<HighScoreEntry>();
        }
    }

    private void WriteHighScores(HighScoreEntry[] scores)
    {
        var temporaryPath = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var created = false;
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                JsonSerializer.Serialize(stream, scores);
                stream.Flush(true);
            }
            File.Move(temporaryPath, _path, true);
        }
        finally
        {
            if (created)
                File.Delete(temporaryPath);
        }
    }

    private static void ValidateEntry(HighScoreEntry entry)
    {
        if (entry is null)
            throw new ArgumentNullException(nameof(entry));
        if (string.IsNullOrEmpty(entry.PlayerName) || entry.PlayerName.Length is < 3 or > 16 ||
            entry.PlayerName.Any(character => !char.IsAsciiLetterOrDigit(character)) ||
            entry.Score < 0 || entry.LevelNumber < 1 ||
            (!string.IsNullOrEmpty(entry.RunId) && !Guid.TryParseExact(entry.RunId, "N", out _)))
            throw new InvalidDataException("Invalid high score entry.");
    }
}
