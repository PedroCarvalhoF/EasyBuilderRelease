namespace EasyBuilderRelease;

internal sealed class ReleaseRunOptions
{
    public TimeSpan MauiTimeout { get; init; } = TimeSpan.FromHours(3);
    public TimeSpan OtherTimeout { get; init; } = TimeSpan.FromHours(1);
    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan NoOutputWarningAfter { get; init; } = TimeSpan.FromMinutes(5);

    public TimeSpan TimeoutFor(ReleaseKind kind) => kind is ReleaseKind.MauiAndroid or ReleaseKind.MauiWindows
        ? MauiTimeout
        : OtherTimeout;
}
