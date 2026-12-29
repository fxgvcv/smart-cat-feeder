namespace Feeder.Application.Abstractions;

/// <summary>
/// Starts a remote tare through the Commands Function HTTP API.
/// </summary>
public interface ICommandsTareClient
{
    /// <summary>
    /// POSTs <c>/api/devices/{deviceId}/tare</c> and returns the <c>request_id</c>.
    /// </summary>
    Task<string> RequestTareAsync(string deviceId, CancellationToken cancellationToken);
}
