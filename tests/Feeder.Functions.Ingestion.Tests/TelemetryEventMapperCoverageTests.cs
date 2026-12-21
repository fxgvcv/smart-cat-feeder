using System.Text;
using Feeder.Functions.Ingestion;

namespace Feeder.Functions.Ingestion.Tests;

public sealed class TelemetryEventMapperCoverageTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_CloudEvent_body_is_invalid(string? body)
    {
        var result = TelemetryEventMapper.Map(body, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void CloudEvent_that_is_not_an_object_is_invalid()
    {
        var result = TelemetryEventMapper.Map("[]", CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Missing_specversion_is_invalid()
    {
        var json = """
            {
              "id": "1",
              "subject": "feeder/feeder-01/telemetry",
              "data": {"ts":1765890000123,"weight_g":312.4,"stable":true,"seq":1024}
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Missing_subject_is_invalid()
    {
        var json = """
            {
              "specversion": "1.0",
              "id": "1",
              "data": {"ts":1765890000123,"weight_g":312.4,"stable":true,"seq":1024}
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Telemetry_suffix_with_missing_device_is_invalid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(subject: "feeder/telemetry"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Blank_subject_is_invalid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(subject: " "),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Unrecognized_subject_is_skipped_and_not_invalid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.NonTelemetry("other/device/event"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Skipped, result.Outcome);
    }

    [Fact]
    public void Telemetry_CloudEvent_without_payload_is_invalid()
    {
        var json = """
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry"
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Data_as_JSON_string_maps_one_reading()
    {
        var json = $$"""
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry",
              "data": "{{CloudEventFixtures.ValidPayloadJson.Replace("\"", "\\\"", StringComparison.Ordinal)}}"
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
        Assert.NotNull(result.Reading);
        Assert.Equal(CloudEventFixtures.DeviceId, result.Reading.Reading.DeviceId);
    }

    [Fact]
    public void Non_object_data_is_invalid()
    {
        var json = """
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry",
              "data": 12
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Empty_data_base64_is_invalid()
    {
        var json = """
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry",
              "data_base64": ""
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Invalid_data_base64_is_invalid()
    {
        var json = """
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry",
              "data_base64": "%%%"
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Payload_that_is_not_JSON_is_invalid()
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("not-json"));
        var json = $$"""
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry",
              "data_base64": "{{encoded}}"
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Payload_that_is_not_an_object_is_invalid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithDataBase64("[]"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Stable_that_is_not_a_boolean_is_invalid()
    {
        var payload = """{"ts":1765890000123,"weight_g":312.4,"stable":"yes","seq":1024}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Missing_seq_is_invalid()
    {
        var payload = """{"ts":1765890000123,"weight_g":312.4,"stable":true}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Null_data_falls_back_to_data_base64()
    {
        var encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(CloudEventFixtures.ValidPayloadJson));
        var json = $$"""
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry",
              "data": null,
              "data_base64": "{{encoded}}"
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
    }

    [Fact]
    public void Empty_data_string_is_invalid()
    {
        var json = """
            {
              "specversion": "1.0",
              "subject": "feeder/feeder-01/telemetry",
              "data": ""
            }
            """;

        var result = TelemetryEventMapper.Map(json, CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Missing_ts_is_invalid()
    {
        var payload = """{"weight_g":312.4,"stable":true,"seq":1024}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Ts_outside_supported_range_is_invalid()
    {
        var payload = """{"ts":9223372036854775807,"weight_g":312.4,"stable":true,"seq":1024}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Missing_stable_is_invalid()
    {
        var payload = """{"ts":1765890000123,"weight_g":312.4,"seq":1024}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Negative_seq_is_invalid()
    {
        var payload = """{"ts":1765890000123,"weight_g":312.4,"stable":true,"seq":-1}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public void Weight_g_below_minus_500_is_invalid()
    {
        var payload = """{"ts":1765890000123,"weight_g":-500.1,"stable":true,"seq":1024}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
    }
}
