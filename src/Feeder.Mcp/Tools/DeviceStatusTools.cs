using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Feeder.Application.Queries;
using Feeder.Domain.Services;
using Feeder.Domain.ValueObjects;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Feeder.Mcp.Tools;

/// <summary>
/// Read-only MCP tools that query device presence through <see cref="GetDevicePresence"/>.
/// </summary>
[McpServerToolType]
public sealed class DeviceStatusTools
{
    internal const string ToolDescription =
        "Answers whether a cat feeder is online. " +
        "Returns presence online, offline, or unknown, plus last-seen time, firmware, RSSI, and uptime. " +
        "offline means a Last Will was received, or no status message within the configured offline window (offline_after_seconds, 600 by default). " +
        "unknown means the device has never been seen. " +
        "Optional device_id defaults to the configured feeder (feeder-01 unless overridden) and must match feeder-NN.";

    private static readonly JsonSerializerOptions StructuredJson = new()
    {
        PropertyNamingPolicy = null
    };

    private readonly GetDevicePresence _getDevicePresence;
    private readonly TimeProvider _timeProvider;
    private readonly McpOptions _options;
    private readonly PresenceThresholds _thresholds;

    public DeviceStatusTools(
        GetDevicePresence getDevicePresence,
        TimeProvider timeProvider,
        McpOptions options,
        PresenceThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(getDevicePresence);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(thresholds);
        _getDevicePresence = getDevicePresence;
        _timeProvider = timeProvider;
        _options = options;
        _thresholds = thresholds;
    }

    [McpServerTool(Name = "get_device_status", ReadOnly = true, UseStructuredContent = true, OutputSchemaType = typeof(DeviceStatusResult))]
    [Description(ToolDescription)]
    public async Task<CallToolResult> GetDeviceStatus(
        [Description("Device identifier in feeder-NN form, for example feeder-01. Omit to use the configured default device.")]
        string? device_id = null,
        CancellationToken cancellationToken = default)
    {
        var deviceId = string.IsNullOrWhiteSpace(device_id) ? _options.DefaultDeviceId : device_id;
        if (!DeviceIdFormat.IsValid(deviceId))
        {
            throw new McpException(
                $"device_id must match feeder-NN (for example feeder-01). Received '{deviceId}'.");
        }

        var presence = await _getDevicePresence
            .ExecuteAsync(deviceId, cancellationToken)
            .ConfigureAwait(false);

        var result = Map(deviceId, presence, _timeProvider.GetUtcNow(), _thresholds.OfflineAfterSeconds);
        var structured = JsonSerializer.SerializeToElement(result, StructuredJson);

        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = FormatText(result) }],
            StructuredContent = structured
        };
    }

    internal static DeviceStatusResult Map(
        string deviceId,
        DevicePresenceResult presence,
        DateTimeOffset now,
        int offlineAfterSeconds)
    {
        int? secondsSinceLastSeen = null;
        string? lastSeenAt = null;
        if (presence.LastSeenAt is { } seen)
        {
            var utc = seen.ToUniversalTime();
            lastSeenAt = utc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
            var elapsed = now.ToUniversalTime() - utc;
            secondsSinceLastSeen = elapsed < TimeSpan.Zero ? 0 : (int)elapsed.TotalSeconds;
        }

        var firmware = presence.Firmware;
        return new DeviceStatusResult(
            deviceId,
            FormatPresence(presence.Presence),
            FormatReason(presence.Reason),
            lastSeenAt,
            secondsSinceLastSeen,
            firmware,
            firmware is not null && firmware.Contains("+sim", StringComparison.Ordinal),
            presence.Rssi,
            presence.UptimeSeconds,
            offlineAfterSeconds);
    }

    internal static string FormatText(DeviceStatusResult result)
    {
        return result.Presence switch
        {
            "online" => $"{result.DeviceId} is online.",
            "offline" when result.Reason == "last_will" => $"{result.DeviceId} is offline: Last Will.",
            "offline" when result.Reason == "silent" =>
                $"{result.DeviceId} is offline: no status message within the configured offline window (offline_after_seconds, 600 by default).",
            "offline" => $"{result.DeviceId} is offline.",
            "unknown" => $"{result.DeviceId} is unknown: never seen.",
            _ => $"{result.DeviceId} presence is {result.Presence}."
        };
    }

    private static string FormatPresence(Presence presence) =>
        presence switch
        {
            Presence.Online => "online",
            Presence.Offline => "offline",
            Presence.Unknown => "unknown",
            _ => presence.ToString().ToLowerInvariant()
        };

    private static string? FormatReason(PresenceReason? reason) =>
        reason switch
        {
            null => null,
            PresenceReason.LastWill => "last_will",
            PresenceReason.Silent => "silent",
            PresenceReason.NeverSeen => "never_seen",
            _ => reason.Value.ToString().ToLowerInvariant()
        };
}
