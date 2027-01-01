using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Feeder.Domain.ValueObjects;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Maps Event Grid MQTT CloudEvents to telemetry readings, device status, or tare results.
/// Unknown JSON fields are ignored. Invalid events never throw.
/// </summary>
public static partial class TelemetryEventMapper
{
    private const decimal MinWeightGrams = -500m;
    private const decimal MaxWeightGrams = 6000m;

    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex FirmwareSemver();

    /// <summary>
    /// Maps one CloudEvent body. <paramref name="enqueuedAt"/> is the Event Hubs enqueue time.
    /// </summary>
    public static TelemetryMapResult Map(string? cloudEventJson, DateTimeOffset enqueuedAt)
    {
        if (string.IsNullOrWhiteSpace(cloudEventJson))
        {
            return TelemetryMapResult.Invalid("CloudEvent body is empty.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(cloudEventJson);
        }
        catch (JsonException)
        {
            return TelemetryMapResult.Invalid("CloudEvent body is not valid JSON.");
        }

        using (document)
        {
            return MapDocument(document.RootElement, enqueuedAt);
        }
    }

    private static TelemetryMapResult MapDocument(JsonElement root, DateTimeOffset enqueuedAt)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return TelemetryMapResult.Invalid("CloudEvent body is not a JSON object.");
        }

        if (!root.TryGetProperty("specversion", out var specVersion)
            || specVersion.ValueKind != JsonValueKind.String
            || specVersion.GetString() != "1.0")
        {
            return TelemetryMapResult.Invalid("CloudEvent specversion must be 1.0.");
        }

        if (!root.TryGetProperty("subject", out var subjectElement)
            || subjectElement.ValueKind != JsonValueKind.String)
        {
            return TelemetryMapResult.Invalid("CloudEvent subject is missing.");
        }

        var subject = subjectElement.GetString();
        var subjectKind = ClassifySubject(subject, out var deviceId);
        if (subjectKind == SubjectKind.Skipped)
        {
            return TelemetryMapResult.Skip("Subject is not a telemetry or status topic.");
        }

        if (subjectKind == SubjectKind.Malformed)
        {
            return TelemetryMapResult.Invalid("Subject is malformed.");
        }

        if (!TryReadPayloadJson(root, out var payloadJson, out var payloadError))
        {
            return TelemetryMapResult.Invalid(payloadError);
        }

        return subjectKind switch
        {
            SubjectKind.Telemetry => MapTelemetryPayload(payloadJson, deviceId, enqueuedAt),
            SubjectKind.Status => MapStatusPayload(payloadJson, deviceId, enqueuedAt),
            SubjectKind.TareResult => MapTareResultPayload(payloadJson, deviceId),
            _ => TelemetryMapResult.Skip("Subject is not a telemetry, status, or tare result topic.")
        };
    }

    private static TelemetryMapResult MapTelemetryPayload(
        string payloadJson,
        string deviceId,
        DateTimeOffset enqueuedAt)
    {
        JsonDocument payloadDocument;
        try
        {
            payloadDocument = JsonDocument.Parse(payloadJson);
        }
        catch (JsonException)
        {
            return TelemetryMapResult.Invalid("Telemetry payload is not valid JSON.");
        }

        using (payloadDocument)
        {
            var payload = payloadDocument.RootElement;
            if (payload.ValueKind != JsonValueKind.Object)
            {
                return TelemetryMapResult.Invalid("Telemetry payload is not a JSON object.");
            }

            if (!TryReadInt64(payload, "ts", out var timestampMs))
            {
                return TelemetryMapResult.Invalid("Field ts is missing or not an integer.");
            }

            DateTimeOffset timestamp;
            try
            {
                timestamp = DateTimeOffset.FromUnixTimeMilliseconds(timestampMs);
            }
            catch (ArgumentOutOfRangeException)
            {
                return TelemetryMapResult.Invalid("Field ts is outside the supported range.");
            }

            if (!TryReadDecimal(payload, "weight_g", out var weightGrams)
                || weightGrams < MinWeightGrams
                || weightGrams > MaxWeightGrams)
            {
                return TelemetryMapResult.Invalid("Field weight_g is missing or out of range.");
            }

            if (!payload.TryGetProperty("stable", out var stableElement)
                || (stableElement.ValueKind != JsonValueKind.True
                    && stableElement.ValueKind != JsonValueKind.False))
            {
                return TelemetryMapResult.Invalid("Field stable is missing or not a boolean.");
            }

            if (!TryReadInt32(payload, "seq", out var sequence) || sequence < 0)
            {
                return TelemetryMapResult.Invalid("Field seq is missing or not an integer >= 0.");
            }

            DateTimeOffset? lastTareAt = null;
            if (payload.TryGetProperty("last_tare_ts", out _))
            {
                if (!TryReadInt64(payload, "last_tare_ts", out var lastTareMs) || lastTareMs < 0)
                {
                    return TelemetryMapResult.Invalid("Field last_tare_ts is not an integer >= 0.");
                }

                if (lastTareMs > 0)
                {
                    try
                    {
                        lastTareAt = DateTimeOffset.FromUnixTimeMilliseconds(lastTareMs);
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        return TelemetryMapResult.Invalid("Field last_tare_ts is outside the supported range.");
                    }
                }
            }

            var reading = new WeightReading(
                deviceId,
                timestamp,
                weightGrams,
                stableElement.GetBoolean(),
                sequence,
                lastTareAt);

            return TelemetryMapResult.ForReading(new IncomingReading(reading, enqueuedAt));
        }
    }

    private static TelemetryMapResult MapStatusPayload(
        string payloadJson,
        string deviceId,
        DateTimeOffset enqueuedAt)
    {
        JsonDocument payloadDocument;
        try
        {
            payloadDocument = JsonDocument.Parse(payloadJson);
        }
        catch (JsonException)
        {
            return TelemetryMapResult.Invalid("Status payload is not valid JSON.");
        }

        using (payloadDocument)
        {
            var payload = payloadDocument.RootElement;
            if (payload.ValueKind != JsonValueKind.Object)
            {
                return TelemetryMapResult.Invalid("Status payload is not a JSON object.");
            }

            if (!payload.TryGetProperty("online", out var onlineElement)
                || (onlineElement.ValueKind != JsonValueKind.True
                    && onlineElement.ValueKind != JsonValueKind.False))
            {
                return TelemetryMapResult.Invalid("Field online is missing or not a boolean.");
            }

            if (onlineElement.ValueKind == JsonValueKind.False)
            {
                // Last Will contract form: {"online": false}. Extra fields are ignored.
                var lastWill = new DeviceStatus(
                    deviceId,
                    enqueuedAt,
                    IsLastWill: true,
                    Firmware: null,
                    UptimeSeconds: null,
                    Rssi: null,
                    CalibrationFactor: null,
                    LastTareAt: null,
                    TimeSynced: null,
                    DeviceTimestamp: null);
                return TelemetryMapResult.ForStatus(lastWill);
            }

            return MapOnlineStatusPayload(payload, deviceId, enqueuedAt);
        }
    }

    private static TelemetryMapResult MapOnlineStatusPayload(
        JsonElement payload,
        string deviceId,
        DateTimeOffset enqueuedAt)
    {
        if (!TryReadInt64(payload, "ts", out var timestampMs) || timestampMs < 1_700_000_000_000L)
        {
            return TelemetryMapResult.Invalid("Field ts is missing or below the contract minimum.");
        }

        DateTimeOffset deviceTimestamp;
        try
        {
            deviceTimestamp = DateTimeOffset.FromUnixTimeMilliseconds(timestampMs);
        }
        catch (ArgumentOutOfRangeException)
        {
            return TelemetryMapResult.Invalid("Field ts is outside the supported range.");
        }

        if (!payload.TryGetProperty("fw", out var firmwareElement)
            || firmwareElement.ValueKind != JsonValueKind.String)
        {
            return TelemetryMapResult.Invalid("Field fw is missing or not a string.");
        }

        var firmware = firmwareElement.GetString();
        if (string.IsNullOrEmpty(firmware) || !FirmwareSemver().IsMatch(firmware))
        {
            return TelemetryMapResult.Invalid("Field fw is missing or not a semver string.");
        }

        if (!TryReadInt32(payload, "uptime_s", out var uptimeSeconds) || uptimeSeconds < 0)
        {
            return TelemetryMapResult.Invalid("Field uptime_s is missing or not an integer >= 0.");
        }

        if (!TryReadInt32(payload, "rssi", out var rssi))
        {
            return TelemetryMapResult.Invalid("Field rssi is missing or not an integer.");
        }

        if (!TryReadDecimal(payload, "cal_factor", out var calibrationFactor))
        {
            return TelemetryMapResult.Invalid("Field cal_factor is missing or not a number.");
        }

        if (!TryReadInt64(payload, "last_tare_ts", out var lastTareMs) || lastTareMs < 0)
        {
            return TelemetryMapResult.Invalid("Field last_tare_ts is missing or not an integer >= 0.");
        }

        DateTimeOffset? lastTareAt = null;
        if (lastTareMs > 0)
        {
            try
            {
                lastTareAt = DateTimeOffset.FromUnixTimeMilliseconds(lastTareMs);
            }
            catch (ArgumentOutOfRangeException)
            {
                return TelemetryMapResult.Invalid("Field last_tare_ts is outside the supported range.");
            }
        }

        if (!payload.TryGetProperty("time_synced", out var timeSyncedElement)
            || (timeSyncedElement.ValueKind != JsonValueKind.True
                && timeSyncedElement.ValueKind != JsonValueKind.False))
        {
            return TelemetryMapResult.Invalid("Field time_synced is missing or not a boolean.");
        }

        var status = new DeviceStatus(
            deviceId,
            enqueuedAt,
            IsLastWill: false,
            Firmware: firmware,
            UptimeSeconds: uptimeSeconds,
            Rssi: rssi,
            CalibrationFactor: calibrationFactor,
            LastTareAt: lastTareAt,
            TimeSynced: timeSyncedElement.GetBoolean(),
            DeviceTimestamp: deviceTimestamp);

        return TelemetryMapResult.ForStatus(status);
    }

    private static bool TryReadPayloadJson(JsonElement root, out string payloadJson, out string error)
    {
        payloadJson = string.Empty;
        error = "CloudEvent has neither data nor data_base64.";

        if (root.TryGetProperty("data", out var data) && data.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            if (data.ValueKind == JsonValueKind.Object)
            {
                payloadJson = data.GetRawText();
                return true;
            }

            if (data.ValueKind == JsonValueKind.String)
            {
                var text = data.GetString();
                if (string.IsNullOrEmpty(text))
                {
                    return false;
                }

                payloadJson = text;
                return true;
            }

            error = "CloudEvent data is not a JSON object or string.";
            return false;
        }

        if (!root.TryGetProperty("data_base64", out var dataBase64)
            || dataBase64.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var encoded = dataBase64.GetString();
        if (string.IsNullOrEmpty(encoded))
        {
            error = "CloudEvent data_base64 is empty.";
            return false;
        }

        try
        {
            payloadJson = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            return true;
        }
        catch (FormatException)
        {
            error = "CloudEvent data_base64 is not valid Base64.";
            return false;
        }
    }

    private static SubjectKind ClassifySubject(string? subject, out string deviceId)
    {
        deviceId = string.Empty;
        if (string.IsNullOrWhiteSpace(subject))
        {
            return SubjectKind.Malformed;
        }

        var parts = subject.Split('/');
        if (parts.Length == 3
            && parts[0] == "feeder"
            && parts[2] == "telemetry")
        {
            if (!DeviceIdFormat.IsValid(parts[1]))
            {
                return SubjectKind.Malformed;
            }

            deviceId = parts[1];
            return SubjectKind.Telemetry;
        }

        if (parts.Length == 3
            && parts[0] == "feeder"
            && parts[2] == "status")
        {
            if (!DeviceIdFormat.IsValid(parts[1]))
            {
                return SubjectKind.Malformed;
            }

            deviceId = parts[1];
            return SubjectKind.Status;
        }

        if (parts.Length == 5
            && parts[0] == "feeder"
            && parts[2] == "cmd"
            && parts[3] == "tare"
            && parts[4] == "result")
        {
            if (!DeviceIdFormat.IsValid(parts[1]))
            {
                return SubjectKind.Malformed;
            }

            deviceId = parts[1];
            return SubjectKind.TareResult;
        }

        // A telemetry-shaped topic that failed the exact match is a bad subject.
        if (LooksLikeTelemetrySubject(parts))
        {
            return SubjectKind.Malformed;
        }

        return SubjectKind.Skipped;
    }

    private static bool LooksLikeTelemetrySubject(string[] parts)
    {
        if (parts.Length == 0)
        {
            return false;
        }

        if (parts[^1] == "telemetry")
        {
            return true;
        }

        return parts[0] == "feeder" && Array.IndexOf(parts, "telemetry") >= 0;
    }

    private static bool TryReadInt64(JsonElement payload, string name, out long value)
    {
        value = 0;
        return payload.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt64(out value);
    }

    private static bool TryReadInt32(JsonElement payload, string name, out int value)
    {
        value = 0;
        return payload.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
    }

    private static bool TryReadDecimal(JsonElement payload, string name, out decimal value)
    {
        value = 0;
        return payload.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetDecimal(out value);
    }

    private enum SubjectKind
    {
        Telemetry,
        Status,
        TareResult,
        Skipped,
        Malformed
    }

    private static TelemetryMapResult MapTareResultPayload(string payloadJson, string deviceId)
    {
        JsonDocument payloadDocument;
        try
        {
            payloadDocument = JsonDocument.Parse(payloadJson);
        }
        catch (JsonException)
        {
            return TelemetryMapResult.Invalid("Tare result payload is not valid JSON.");
        }

        using (payloadDocument)
        {
            var payload = payloadDocument.RootElement;
            if (payload.ValueKind != JsonValueKind.Object)
            {
                return TelemetryMapResult.Invalid("Tare result payload is not a JSON object.");
            }

            if (!payload.TryGetProperty("request_id", out var requestIdElement)
                || requestIdElement.ValueKind != JsonValueKind.String)
            {
                return TelemetryMapResult.Invalid("Field request_id is missing or not a string.");
            }

            var requestId = requestIdElement.GetString();
            if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 36)
            {
                return TelemetryMapResult.Invalid("Field request_id is empty or longer than 36 characters.");
            }

            if (!payload.TryGetProperty("ok", out var okElement)
                || (okElement.ValueKind != JsonValueKind.True && okElement.ValueKind != JsonValueKind.False))
            {
                return TelemetryMapResult.Invalid("Field ok is missing or not a boolean.");
            }

            if (!TryReadInt64(payload, "ts", out var timestampMs))
            {
                return TelemetryMapResult.Invalid("Field ts is missing or not an integer.");
            }

            DateTimeOffset timestamp;
            try
            {
                timestamp = DateTimeOffset.FromUnixTimeMilliseconds(timestampMs);
            }
            catch (ArgumentOutOfRangeException)
            {
                return TelemetryMapResult.Invalid("Field ts is outside the supported range.");
            }

            var ok = okElement.GetBoolean();
            string? error = null;
            if (!ok)
            {
                if (!payload.TryGetProperty("error", out var errorElement)
                    || errorElement.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(errorElement.GetString()))
                {
                    return TelemetryMapResult.Invalid("Field error is required when ok is false.");
                }

                error = errorElement.GetString();
            }

            return TelemetryMapResult.ForTareResult(
                new IncomingTareResult(deviceId, requestId, ok, timestamp, error));
        }
    }
}
