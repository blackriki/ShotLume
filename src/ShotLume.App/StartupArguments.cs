namespace ShotLume.App;

internal static class StartupArguments
{
    public const string Startup = "--startup";

    public static bool IsStartup(IEnumerable<string> args)
    {
        return args.Any(argument =>
            string.Equals(argument, Startup, StringComparison.OrdinalIgnoreCase));
    }
}
