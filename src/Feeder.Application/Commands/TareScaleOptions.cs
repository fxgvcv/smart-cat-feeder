namespace Feeder.Application.Commands;

/// <summary>
/// How long <see cref="TareScale"/> waits for a tare result.
/// </summary>
public sealed class TareScaleOptions
{
    public const int DefaultWaitSeconds = 15;

    public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Seconds to poll <c>GetTareRequest</c> before returning <c>no_response</c>.
    /// </summary>
    public int WaitSeconds { get; init; } = DefaultWaitSeconds;

    /// <summary>
    /// Delay between polls. Tests advance <see cref="TimeProvider"/> instead of waiting on the wall clock.
    /// </summary>
    public TimeSpan PollInterval { get; init; } = DefaultPollInterval;
}
