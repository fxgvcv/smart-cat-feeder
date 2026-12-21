using System.Text;
using System.Text.Json;
using LocalEventGrid;

namespace LocalEventGrid.Tests;

public sealed class CloudEventEnvelopeTests
{
    private static readonly DateTimeOffset EnvelopeTime =
        DateTimeOffset.Parse("2026-12-21T19:00:00Z", null, System.Globalization.DateTimeStyles.RoundtripKind);

    private static readonly Guid EnvelopeId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    [Fact]
    public void Telemetry_publish_puts_json_object_payload_in_data()
    {
        const string payload = """{"ts":1765890000123,"weight_g":312.4,"stable":true,"seq":1024}""";
        var json = CloudEventEnvelope.Create(
            "feeder/feeder-01/telemetry",
            Encoding.UTF8.GetBytes(payload),
            EnvelopeTime,
            EnvelopeId);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("1.0", root.GetProperty("specversion").GetString());
        Assert.Equal("MQTT.EventPublished", root.GetProperty("type").GetString());
        Assert.Equal("local-event-grid", root.GetProperty("source").GetString());
        Assert.Equal("feeder/feeder-01/telemetry", root.GetProperty("subject").GetString());
        Assert.Equal(EnvelopeId.ToString("D"), root.GetProperty("id").GetString());
        Assert.Equal("2026-12-21T19:00:00.0000000Z", root.GetProperty("time").GetString());
        Assert.False(root.TryGetProperty("data_base64", out _));

        var data = root.GetProperty("data");
        Assert.Equal(JsonValueKind.Object, data.ValueKind);
        Assert.Equal(1765890000123, data.GetProperty("ts").GetInt64());
        Assert.Equal(312.4m, data.GetProperty("weight_g").GetDecimal());
        Assert.True(data.GetProperty("stable").GetBoolean());
        Assert.Equal(1024, data.GetProperty("seq").GetInt32());
    }

    [Fact]
    public void Non_json_payload_goes_in_data_base64()
    {
        var payload = Encoding.UTF8.GetBytes("not-json");
        var json = CloudEventEnvelope.Create(
            "feeder/feeder-01/telemetry",
            payload,
            EnvelopeTime,
            EnvelopeId);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("feeder/feeder-01/telemetry", root.GetProperty("subject").GetString());
        Assert.False(root.TryGetProperty("data", out _));
        Assert.Equal(Convert.ToBase64String(payload), root.GetProperty("data_base64").GetString());
    }

    [Fact]
    public void Empty_payload_goes_in_data_base64()
    {
        var json = CloudEventEnvelope.Create(
            "feeder/feeder-01/status",
            ReadOnlySpan<byte>.Empty,
            EnvelopeTime,
            EnvelopeId);

        using var document = JsonDocument.Parse(json);
        Assert.Equal(string.Empty, document.RootElement.GetProperty("data_base64").GetString());
    }

    [Fact]
    public void Json_array_payload_goes_in_data_base64()
    {
        var payload = Encoding.UTF8.GetBytes("[1,2]");
        var json = CloudEventEnvelope.Create(
            "feeder/feeder-01/telemetry",
            payload,
            EnvelopeTime,
            EnvelopeId);

        using var document = JsonDocument.Parse(json);
        Assert.False(document.RootElement.TryGetProperty("data", out _));
        Assert.Equal(Convert.ToBase64String(payload), document.RootElement.GetProperty("data_base64").GetString());
    }

    [Fact]
    public void Empty_subject_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            CloudEventEnvelope.Create(string.Empty, "x"u8, EnvelopeTime, EnvelopeId));
    }
}
