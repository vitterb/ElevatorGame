using System.Text.Json;
using ElevatorAction.Business;

namespace ElevatorAction.Data;

public sealed class FileProgressRepository(string path) : IProgressRepository
{
    private readonly string _path = Path.GetFullPath(path);
    private readonly object _sync = new();
    private ProgressSnapshot? _observed;

    public SavedProgress LoadProgress()
    {
        lock (_sync)
        {
            _observed = ReadProgress();
            return new SavedProgress(_observed.Progress.CompletedLevels.ToArray(), _observed.Progress.Checkpoint,
                _observed.Progress.PendingHighScore);
        }
    }

    public IReadOnlyList<int> LoadCompletedLevels() => LoadProgress().CompletedLevels;

    public RunCheckpoint? LoadCheckpoint() => LoadProgress().Checkpoint;

    private ProgressSnapshot ReadProgress()
    {
        try
        {
            using var stream = File.OpenRead(_path);
            try
            {
                using var document = JsonDocument.Parse(stream);
                var progress = document.RootElement.ValueKind == JsonValueKind.Array
                    ? new ProgressFile(document.RootElement.Deserialize<int[]>()!, null)
                    : document.RootElement.Deserialize<ProgressFile>();
                if (progress?.CompletedLevels is null || progress.CompletedLevels.Any(level => level < 1) ||
                    progress.Revision < 0 ||
                    (progress.Checkpoint is not null &&
                     (progress.Checkpoint.LevelNumber < 1 || progress.Checkpoint.Lives < 1 ||
                      progress.Checkpoint.Score < 0)) ||
                    (progress.PendingHighScore is not null && !IsValidPendingHighScore(progress.PendingHighScore)))
                    throw new InvalidDataException($"Invalid level progress in '{_path}'.");
                return new ProgressSnapshot(
                    progress with { CompletedLevels = progress.CompletedLevels.Distinct().Order().ToArray() }, true);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"Invalid level progress in '{_path}'.", exception);
            }
        }
        catch (FileNotFoundException)
        {
            return new ProgressSnapshot(new ProgressFile(Array.Empty<int>(), null), false);
        }
        catch (DirectoryNotFoundException)
        {
            return new ProgressSnapshot(new ProgressFile(Array.Empty<int>(), null), false);
        }
    }

    public void SaveCheckpoint(RunCheckpoint? checkpoint)
    {
        ValidateCheckpoint(checkpoint);
        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using var progressLock = new FileStream(_path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            var current = ReadProgress();
            EnsureCurrent(current);
            Save(current.Progress with { Checkpoint = checkpoint, Revision = NextRevision(current.Progress) });
        }
    }

    public IReadOnlyList<int> RecordCompletedLevel(int levelNumber, RunCheckpoint? nextCheckpoint = null)
    {
        if (levelNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(levelNumber));
        ValidateCheckpoint(nextCheckpoint);
        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using var progressLock = new FileStream(_path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            var current = ReadProgress();
            EnsureCurrent(current);
            var progress = current.Progress;
            var levels = progress.CompletedLevels.Append(levelNumber).Distinct().Order().ToArray();
            Save(new ProgressFile(levels, nextCheckpoint ?? progress.Checkpoint, NextRevision(progress),
                progress.PendingHighScore));
            return levels.ToArray();
        }
    }

    public void SaveGameOver(HighScoreEntry? pendingHighScore)
    {
        if (pendingHighScore is not null && !IsValidPendingHighScore(pendingHighScore))
            throw new ArgumentOutOfRangeException(nameof(pendingHighScore));
        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using var progressLock = new FileStream(_path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            var current = ReadProgress();
            EnsureCurrent(current);
            Save(current.Progress with
            {
                Checkpoint = null,
                PendingHighScore = pendingHighScore,
                Revision = NextRevision(current.Progress)
            });
        }
    }

    public void ClearPendingHighScore(string runId)
    {
        if (!Guid.TryParseExact(runId, "N", out _))
            throw new ArgumentException("A valid high-score run ID is required.", nameof(runId));
        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using var progressLock = new FileStream(_path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            var current = ReadProgress();
            EnsureCurrent(current);
            if (current.Progress.PendingHighScore?.RunId != runId)
                throw new ProgressConflictException();
            Save(current.Progress with
            {
                PendingHighScore = null,
                Revision = NextRevision(current.Progress)
            });
        }
    }

    private void EnsureCurrent(ProgressSnapshot current)
    {
        if (_observed is not null &&
            (_observed.Exists != current.Exists ||
             _observed.Progress.Revision != current.Progress.Revision ||
             _observed.Progress.Checkpoint != current.Progress.Checkpoint ||
             _observed.Progress.PendingHighScore != current.Progress.PendingHighScore ||
             !_observed.Progress.CompletedLevels.SequenceEqual(current.Progress.CompletedLevels)))
            throw new ProgressConflictException();
    }

    private static long NextRevision(ProgressFile progress) =>
        progress.Revision == long.MaxValue
            ? throw new InvalidDataException("Progress revision cannot be incremented.")
            : progress.Revision + 1;

    private void Save(ProgressFile progress)
    {
        WriteProgress(progress);
        _observed = new ProgressSnapshot(progress, true);
    }

    private void WriteProgress(ProgressFile progress)
    {
        var temporaryPath = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var created = false;
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                JsonSerializer.Serialize(stream, progress);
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

    private static void ValidateCheckpoint(RunCheckpoint? checkpoint)
    {
        if (checkpoint is not null &&
            (checkpoint.LevelNumber < 1 || checkpoint.Lives < 1 || checkpoint.Score < 0))
            throw new ArgumentOutOfRangeException(nameof(checkpoint));
    }

    private static bool IsValidPendingHighScore(HighScoreEntry entry) =>
        !string.IsNullOrEmpty(entry.PlayerName) && entry.PlayerName.Length is >= 3 and <= 16 &&
        entry.PlayerName.All(char.IsAsciiLetterOrDigit) && entry.Score >= 0 && entry.LevelNumber >= 1 &&
        Guid.TryParseExact(entry.RunId, "N", out _);

    private sealed record ProgressFile(int[] CompletedLevels, RunCheckpoint? Checkpoint, long Revision = 0,
        HighScoreEntry? PendingHighScore = null);
    private sealed record ProgressSnapshot(ProgressFile Progress, bool Exists);
}
