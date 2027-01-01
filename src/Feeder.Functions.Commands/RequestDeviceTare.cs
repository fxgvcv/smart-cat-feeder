using Feeder.Application.Commands;
using Feeder.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Feeder.Functions.Commands;

/// <summary>
/// HTTP trigger that starts a remote tare. Returns 202 with the request id. Does not wait for the device result.
/// </summary>
public sealed class RequestDeviceTare
{
    private readonly RequestTare _requestTare;

    public RequestDeviceTare(RequestTare requestTare)
    {
        ArgumentNullException.ThrowIfNull(requestTare);
        _requestTare = requestTare;
    }

    [Function(nameof(RequestDeviceTare))]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "devices/{deviceId}/tare")]
        HttpRequest request,
        string deviceId,
        CancellationToken cancellationToken)
    {
        _ = request;
        if (!DeviceIdFormat.IsValid(deviceId))
        {
            return new BadRequestObjectResult(new { error = "device_id must match feeder-NN." });
        }

        var tareRequest = await _requestTare.ExecuteAsync(deviceId, cancellationToken).ConfigureAwait(false);
        return new AcceptedResult(
            location: null,
            value: new Dictionary<string, string> { ["request_id"] = tareRequest.RequestId });
    }
}
