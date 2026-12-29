namespace Feeder.Application.Commands;

/// <summary>
/// Outcome of <see cref="TareScale"/>.
/// </summary>
public enum TareScaleOutcome
{
    Succeeded,
    Failed,
    NoResponse,
    NotSent
}
