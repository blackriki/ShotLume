namespace ShotLume.App.Output;

public sealed record CachePolicy(TimeSpan MaxAge, long MaxBytes)
{
    public static CachePolicy Default { get; } = new(TimeSpan.FromDays(7), 200L * 1024 * 1024);
}
