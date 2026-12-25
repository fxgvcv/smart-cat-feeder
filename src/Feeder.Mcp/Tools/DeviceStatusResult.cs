using System.Text.Json.Serialization;

namespace Feeder.Mcp.Tools;

/// <summary>
/// Structured <c>get_device_status</c> payload. Field names are snake_case.
/// </summary>
public sealed record DeviceStatusResult(
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("presence")] string Presence,
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("last_seen_at")] string? LastSeenAt,
    [property: JsonPropertyName("seconds_since_last_seen")] int? SecondsSinceLastSeen,
    [property: JsonPropertyName("firmware")] string? Firmware,
    [property: JsonPropertyName("is_simulator")] bool IsSimulator,
    [property: JsonPropertyName("rssi_dbm")] int? RssiDbm,
    [property: JsonPropertyName("uptime_seconds")] int? UptimeSeconds,
    [property: JsonPropertyName("offline_after_seconds")] int OfflineAfterSeconds);
