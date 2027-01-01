namespace Feeder.Infrastructure.Hosting;

/// <summary>
/// Optional log prefix so each host can keep its existing startup warning text.
/// </summary>
public sealed class PresenceThresholdsWarningOptions
{
    public string? MessagePrefix { get; init; }

    public bool ThrowIfStopCancelled { get; init; }
}
