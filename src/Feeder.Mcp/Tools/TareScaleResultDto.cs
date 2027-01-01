using System.Text.Json.Serialization;

namespace Feeder.Mcp.Tools;

/// <summary>
/// Structured <c>tare_scale</c> payload. Field names are snake_case.
/// </summary>
public sealed record TareScaleResultDto(
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("request_id")] string? RequestId,
    [property: JsonPropertyName("outcome")] string Outcome,
    [property: JsonPropertyName("error_code")] string? ErrorCode,
    [property: JsonPropertyName("elapsed_seconds")] double ElapsedSeconds,
    [property: JsonPropertyName("reason")] string? Reason);
