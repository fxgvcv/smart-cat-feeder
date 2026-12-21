using Feeder.Functions.Ingestion;

namespace Feeder.Functions.Ingestion.Tests;

public sealed class TelemetryEventMapperTests
{
    [Fact]
    public void Valid_telemetry_CloudEvent_with_data_maps_one_reading()
    {
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
        Assert.NotNull(result.Reading);
        var reading = result.Reading;
        Assert.Equal(CloudEventFixtures.DeviceId, reading.Reading.DeviceId);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(CloudEventFixtures.TimestampMs), reading.Reading.Timestamp);
        Assert.Equal(CloudEventFixtures.WeightGrams, reading.Reading.WeightGrams);
        Assert.True(reading.Reading.IsStable);
        Assert.Equal(CloudEventFixtures.Sequence, reading.Reading.Sequence);
        Assert.Equal(CloudEventFixtures.EnqueuedAt, reading.EnqueuedAt);
    }

    [Fact]
    public void Valid_telemetry_CloudEvent_with_data_base64_maps_one_reading()
    {
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithDataBase64(), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
        Assert.NotNull(result.Reading);
        var reading = result.Reading;
        Assert.Equal(CloudEventFixtures.DeviceId, reading.Reading.DeviceId);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(CloudEventFixtures.TimestampMs), reading.Reading.Timestamp);
        Assert.Equal(CloudEventFixtures.WeightGrams, reading.Reading.WeightGrams);
        Assert.True(reading.Reading.IsStable);
        Assert.Equal(CloudEventFixtures.Sequence, reading.Reading.Sequence);
        Assert.Equal(CloudEventFixtures.EnqueuedAt, reading.EnqueuedAt);
    }

    [Theory]
    [InlineData("feeder/feeder-01/status")]
    [InlineData("feeder/feeder-01/cmd/tare/result")]
    public void Status_and_tare_result_subjects_are_skipped_and_not_invalid(string subject)
    {
        var result = TelemetryEventMapper.Map(CloudEventFixtures.NonTelemetry(subject), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Skipped, result.Outcome);
        Assert.Null(result.Reading);
    }

    [Fact]
    public void Bad_JSON_is_skipped_and_counted_as_invalid()
    {
        var result = TelemetryEventMapper.Map("{not-json", CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
    }

    [Fact]
    public void Missing_weight_g_is_skipped_and_counted_as_invalid()
    {
        var payload = """{"ts":1765890000123,"stable":true,"seq":1024}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
    }

    [Fact]
    public void Weight_g_above_6000_is_skipped_and_counted_as_invalid()
    {
        var payload = """{"ts":1765890000123,"weight_g":6000.1,"stable":true,"seq":1024}""";
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(payload), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
    }

    [Fact]
    public void Malformed_subject_is_skipped_and_counted_as_invalid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(subject: "feeder/feeder-01/telemetry/extra"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
    }
}
