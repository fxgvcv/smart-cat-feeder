using System.Text;
using System.Text.Json;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;

namespace Feeder.Functions.Ingestion;

/// <summary>
/// Maps Event Grid MQTT CloudEvents to telemetry readings.
/// Unknown JSON fields are ignored. Invalid events never throw.
/// </summary>
public static class TelemetryEventMapper
{
    private const decimal MinWeightGrams = -500m;
    private const decimal MaxWeightGrams = 6000m;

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
            return TelemetryMapResult.Skip("Subject is not a telemetry topic.");
        }

        if (subjectKind == SubjectKind.Malformed)
        {
            return TelemetryMapResult.Invalid("Subject is malformed.");
        }

        if (!TryReadPayloadJson(root, out var payloadJson, out var payloadError))
        {
            return TelemetryMapResult.Invalid(payloadError);
        }

        return MapTelemetryPayload(payloadJson, deviceId, enqueuedAt);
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

            var reading = new WeightReading(
                deviceId,
                timestamp,
                weightGrams,
                stableElement.GetBoolean(),
                sequence);

            return TelemetryMapResult.ForReading(new IncomingReading(reading, enqueuedAt));
        }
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
            && parts[1].Length > 0
            && parts[2] == "telemetry")
        {
            deviceId = parts[1];
            return SubjectKind.Telemetry;
        }

        if (parts.Length == 3
            && parts[0] == "feeder"
            && parts[1].Length > 0
            && parts[2] == "status")
        {
            return SubjectKind.Skipped;
        }

        if (parts.Length == 5
            && parts[0] == "feeder"
            && parts[1].Length > 0
            && parts[2] == "cmd"
            && parts[3] == "tare"
            && parts[4] == "result")
        {
            return SubjectKind.Skipped;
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
        Skipped,
        Malformed
    }
}
