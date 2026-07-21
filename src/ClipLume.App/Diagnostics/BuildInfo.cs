using System.Reflection;

namespace ClipLume.App.Diagnostics;

internal static class BuildInfo
{
    private static readonly Assembly Assembly = Assembly.GetExecutingAssembly();

    public static string ProductVersion { get; } = ReadProductVersion();

    public static string InformationalVersion { get; } =
        Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
        ?? "1.0.0+unknown";

    public static string CommitHash { get; } = ReadCommitHash();

    public static string CreateStartupLogMessage(bool startupMode)
    {
        return $"ClipLume starting. Version={ProductVersion} " +
            $"Commit={CommitHash} Startup={startupMode}";
    }

    private static string ReadProductVersion()
    {
        var version = Assembly.GetName().Version;
        return version is null
            ? "1.0.0"
            : $"{version.Major}.{version.Minor}.{version.Build}";
    }

    private static string ReadCommitHash()
    {
        var sourceRevision = InformationalVersion.Split('+').LastOrDefault();
        return sourceRevision is { Length: >= 7 }
            ? sourceRevision[..7]
            : "unknown";
    }
}
