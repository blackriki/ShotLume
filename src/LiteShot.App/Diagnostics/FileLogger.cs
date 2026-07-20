namespace LiteShot.App.Diagnostics;

public sealed class FileLogger
{
    private const long MaxLogBytes = 512 * 1024;
    private const int MaxLogFiles = 4;
    private readonly string _directory;
    private readonly string _path;
    private readonly object _gate = new();

    public FileLogger(string directory)
    {
        _directory = directory;
        _path = Path.Combine(directory, "LiteShot.log");
    }

    public void Info(string message)
    {
        Write("INFO", message, null);
    }

    public void Error(string message, Exception? exception = null)
    {
        Write("ERROR", message, exception);
    }

    private void Write(string level, string message, Exception? exception)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(_directory);
                RotateIfNeeded();
                var line = $"{DateTimeOffset.Now:O} [{level}] {message}";
                if (exception is not null)
                {
                    line += $" {exception.GetType().Name}: {exception.Message}";
                }

                File.AppendAllText(_path, line + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _ = ex;
                // Logging must never take down the tray process.
            }
        }
    }

    private void RotateIfNeeded()
    {
        if (!File.Exists(_path) || new FileInfo(_path).Length <= MaxLogBytes)
        {
            return;
        }

        for (var i = MaxLogFiles - 1; i >= 1; i--)
        {
            var source = Path.Combine(_directory, $"LiteShot.{i}.log");
            var target = Path.Combine(_directory, $"LiteShot.{i + 1}.log");
            TryMove(source, target, overwrite: true);
        }

        TryMove(_path, Path.Combine(_directory, "LiteShot.1.log"), overwrite: true);
    }

    private static void TryMove(string source, string target, bool overwrite)
    {
        try
        {
            if (File.Exists(source))
            {
                File.Move(source, target, overwrite);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ = ex;
            // A locked old log file can be left for the next rotation attempt.
        }
    }
}
