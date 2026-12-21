using System.Text;

namespace Feeder.Functions.Ingestion.Tests;

internal static class CloudEventFixtures
{
    public const string DeviceId = "feeder-01";
    public const string TelemetrySubject = "feeder/feeder-01/telemetry";
    public const long TimestampMs = 1_765_890_000_123;
    public const decimal WeightGrams = 312.4m;
    public const int Sequence = 1024;

    public static readonly DateTimeOffset EnqueuedAt =
        DateTimeOffset.Parse("2026-12-16T12:00:01Z", null, System.Globalization.DateTimeStyles.RoundtripKind);

    public const string ValidPayloadJson =
        """{"ts":1765890000123,"weight_g":312.4,"stable":true,"seq":1024}""";

    public static string TelemetryWithData(string? payloadJson = null, string subject = TelemetrySubject) =>
        $$"""
        {
          "specversion": "1.0",
          "id": "9aeb0fdf-c01e-0131-0922-9eb54906e20",
          "type": "MQTT.EventPublished",
          "source": "feeder-egns",
          "subject": "{{subject}}",
          "data": {{payloadJson ?? ValidPayloadJson}}
        }
        """;

    public static string TelemetryWithDataBase64(string? payloadJson = null, string subject = TelemetrySubject)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson ?? ValidPayloadJson));
        return $$"""
        {
          "specversion": "1.0",
          "id": "9aeb0fdf-c01e-0131-0922-9eb54906e20",
          "type": "MQTT.EventPublished",
          "source": "feeder-egns",
          "subject": "{{subject}}",
          "data_base64": "{{encoded}}"
        }
        """;
    }

    public static string NonTelemetry(string subject) =>
        $$"""
        {
          "specversion": "1.0",
          "id": "status-1",
          "type": "MQTT.EventPublished",
          "source": "feeder-egns",
          "subject": "{{subject}}",
          "data": { "online": true }
        }
        """;
}
