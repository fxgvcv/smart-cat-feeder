using System.Text;
using System.Text.Json;

namespace LocalEventGrid;

/// <summary>
/// Builds the CloudEvent 1.0 envelope that Event Grid uses for MQTT publishes.
/// JSON object payloads go in <c>data</c>; every other payload goes in <c>data_base64</c>.
/// </summary>
internal static class CloudEventEnvelope
{
    public const string SpecVersion = "1.0";
    public const string EventType = "MQTT.EventPublished";
    public const string Source = "local-event-grid";

    public static string Create(string subject, ReadOnlySpan<byte> payload, DateTimeOffset time, Guid id)
    {
        ArgumentException.ThrowIfNullOrEmpty(subject);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("specversion", SpecVersion);
            writer.WriteString("id", id.ToString("D"));
            writer.WriteString("time", FormatUtc(time));
            writer.WriteString("type", EventType);
            writer.WriteString("source", Source);
            writer.WriteString("subject", subject);

            if (TryGetJsonObject(payload, out var document))
            {
                using (document)
                {
                    writer.WritePropertyName("data");
                    document.RootElement.WriteTo(writer);
                }
            }
            else
            {
                writer.WriteString("data_base64", Convert.ToBase64String(payload));
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static bool TryGetJsonObject(ReadOnlySpan<byte> payload, out JsonDocument document)
    {
        document = null!;
        if (payload.IsEmpty)
        {
            return false;
        }

        try
        {
            var parsed = JsonDocument.Parse(payload.ToArray());
            if (parsed.RootElement.ValueKind == JsonValueKind.Object)
            {
                document = parsed;
                return true;
            }

            parsed.Dispose();
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string FormatUtc(DateTimeOffset time) =>
        time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'");
}
