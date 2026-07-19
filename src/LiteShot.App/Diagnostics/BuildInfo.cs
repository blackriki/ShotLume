using System.Reflection;

namespace LiteShot.App.Diagnostics;

internal static class BuildInfo
{
    public static string CommitHash { get; } = ReadCommitHash();

    private static string ReadCommitHash()
    {
        var informationalVersion = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        var sourceRevision = informationalVersion?.Split('+').LastOrDefault();
        return sourceRevision is { Length: >= 7 }
            ? sourceRevision[..7]
            : "unknown";
    }
}
