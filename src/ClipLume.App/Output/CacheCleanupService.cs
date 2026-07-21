namespace ClipLume.App.Output;

public sealed class CacheCleanupService
{
    private readonly string _cacheDirectory;
    private readonly CachePolicy _policy;

    public CacheCleanupService(string cacheDirectory, CachePolicy policy)
    {
        _cacheDirectory = cacheDirectory;
        _policy = policy;
    }

    public void Clean(string? protectedFilePath = null)
    {
        Directory.CreateDirectory(_cacheDirectory);

        var protectedFullPath = protectedFilePath is null
            ? null
            : Path.GetFullPath(protectedFilePath);

        foreach (var file in GetCleanupCandidates(_cacheDirectory, _policy, DateTimeOffset.Now, protectedFullPath))
        {
            TryDelete(file.FullName);
        }
    }

    public static IReadOnlyList<FileInfo> GetCleanupCandidates(
        string cacheDirectory,
        CachePolicy policy,
        DateTimeOffset now,
        string? protectedFullPath)
    {
        if (!Directory.Exists(cacheDirectory))
        {
            return [];
        }

        var protectedPath = protectedFullPath is null ? null : Path.GetFullPath(protectedFullPath);
        var files = Directory.EnumerateFiles(cacheDirectory, "*.png", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .Where(file => !IsProtected(file.FullName, protectedPath))
            .OrderBy(file => file.LastWriteTimeUtc)
            .ToList();

        var candidates = new List<FileInfo>();
        var cutoffUtc = now.Subtract(policy.MaxAge).UtcDateTime;

        foreach (var file in files.Where(file => file.LastWriteTimeUtc < cutoffUtc))
        {
            candidates.Add(file);
        }

        var candidatePaths = new HashSet<string>(candidates.Select(file => file.FullName), StringComparer.OrdinalIgnoreCase);
        var remaining = files.Where(file => !candidatePaths.Contains(file.FullName)).ToList();
        var totalBytes = remaining.Sum(file => SafeLength(file));

        foreach (var file in remaining)
        {
            if (totalBytes <= policy.MaxBytes)
            {
                break;
            }

            candidates.Add(file);
            totalBytes -= SafeLength(file);
        }

        return candidates;
    }

    private static bool IsProtected(string filePath, string? protectedPath)
    {
        return protectedPath is not null
            && string.Equals(Path.GetFullPath(filePath), protectedPath, StringComparison.OrdinalIgnoreCase);
    }

    private static long SafeLength(FileInfo file)
    {
        try
        {
            return file.Length;
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
