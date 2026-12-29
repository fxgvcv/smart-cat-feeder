namespace Feeder.Application.Ingestion;

/// <summary>
/// Result of applying a tare result. Ignored outcomes do not fail the batch.
/// </summary>
public enum HandleTareResultOutcome
{
    Applied,
    UnknownRequest,
    DeviceMismatch,
    AlreadyCompleted
}
