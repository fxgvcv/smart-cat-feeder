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

    [Fact]
    public void Tare_result_subject_with_non_result_payload_is_invalid()
    {
        // Behavior change: cmd/tare/result is no longer skipped. A payload that is not a tare result is invalid.
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.NonTelemetry("feeder/feeder-01/cmd/tare/result"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
        Assert.Null(result.Status);
        Assert.Null(result.TareResult);
    }

    [Fact]
    public void Valid_tare_result_maps_contract_fields()
    {
        var payload = """{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":true,"ts":1765890005000}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload, "feeder/feeder-01/cmd/tare/result"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.TareResult, result.Outcome);
        Assert.NotNull(result.TareResult);
        Assert.Equal("feeder-01", result.TareResult.DeviceId);
        Assert.Equal("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", result.TareResult.RequestId);
        Assert.True(result.TareResult.Ok);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_005_000), result.TareResult.Timestamp);
        Assert.Null(result.TareResult.Error);
    }

    [Fact]
    public void Telemetry_without_last_tare_ts_leaves_LastTareAt_null()
    {
        var result = TelemetryEventMapper.Map(CloudEventFixtures.TelemetryWithData(), CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
        Assert.Null(result.Reading!.Reading.LastTareAt);
    }

    [Fact]
    public void Telemetry_with_last_tare_ts_maps_LastTareAt()
    {
        var payload = """{"ts":1765890000123,"weight_g":0.2,"stable":true,"seq":1025,"last_tare_ts":1765890004000}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
        Assert.Equal(
            DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_004_000),
            result.Reading!.Reading.LastTareAt);
    }

    [Fact]
    public void Telemetry_with_last_tare_ts_zero_leaves_LastTareAt_null()
    {
        var payload = """{"ts":1765890000123,"weight_g":0.2,"stable":true,"seq":1025,"last_tare_ts":0}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
        Assert.Null(result.Reading!.Reading.LastTareAt);
    }

    [Theory]
    [InlineData("""{"ts":1765890000123,"weight_g":0.2,"stable":true,"seq":1025,"last_tare_ts":"nope"}""")]
    [InlineData("""{"ts":1765890000123,"weight_g":0.2,"stable":true,"seq":1025,"last_tare_ts":-1}""")]
    public void Telemetry_with_invalid_last_tare_ts_is_invalid(string payload)
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
    }

    [Fact]
    public void Telemetry_with_last_tare_ts_outside_range_is_invalid()
    {
        var payload =
            """{"ts":1765890000123,"weight_g":0.2,"stable":true,"seq":1025,"last_tare_ts":9223372036854775807}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
    }

    [Fact]
    public void Failed_tare_result_maps_the_error_code()
    {
        var payload =
            """{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":false,"ts":1765890005000,"error":"HX711_NOT_READY"}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload, "feeder/feeder-01/cmd/tare/result"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.TareResult, result.Outcome);
        Assert.NotNull(result.TareResult);
        Assert.False(result.TareResult.Ok);
        Assert.Equal("HX711_NOT_READY", result.TareResult.Error);
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("[]")]
    [InlineData("""{"request_id":"","ok":true,"ts":1765890005000}""")]
    [InlineData("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeeex","ok":true,"ts":1765890005000}""")]
    [InlineData("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ts":1765890005000}""")]
    [InlineData("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":true}""")]
    [InlineData("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":false,"ts":1765890005000}""")]
    [InlineData("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":true,"ts":9223372036854775807}""")]
    public void Invalid_tare_result_payloads_are_invalid(string payloadJson)
    {
        var result = TelemetryEventMapper.Map(
            TareResultCloudEvent(payloadJson),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.TareResult);
    }

    private static string TareResultCloudEvent(string payloadJson)
    {
        var encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(payloadJson));
        return $$"""
        {
          "specversion": "1.0",
          "id": "tare-result-1",
          "type": "MQTT.EventPublished",
          "source": "feeder-egns",
          "subject": "feeder/feeder-01/cmd/tare/result",
          "data_base64": "{{encoded}}"
        }
        """;
    }

    [Fact]
    public void Normal_status_maps_DeviceStatus_with_informative_fields()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Status, result.Outcome);
        Assert.NotNull(result.Status);
        var status = result.Status;
        Assert.Equal(CloudEventFixtures.DeviceId, status.DeviceId);
        Assert.Equal(CloudEventFixtures.EnqueuedAt, status.LastSeenAt);
        Assert.False(status.IsLastWill);
        Assert.Equal("0.1.0", status.Firmware);
        Assert.Equal(3600, status.UptimeSeconds);
        Assert.Equal(-61, status.Rssi);
        Assert.Equal(-7050.0m, status.CalibrationFactor);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1_765_886_400_000), status.LastTareAt);
        Assert.True(status.TimeSynced);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1_765_890_060_000), status.DeviceTimestamp);
    }

    [Fact]
    public void Last_Will_maps_IsLastWill_with_null_informative_fields()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(CloudEventFixtures.LastWillPayloadJson),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Status, result.Outcome);
        Assert.NotNull(result.Status);
        Assert.True(result.Status.IsLastWill);
        Assert.Null(result.Status.Firmware);
        Assert.Null(result.Status.UptimeSeconds);
        Assert.Null(result.Status.Rssi);
        Assert.Null(result.Status.CalibrationFactor);
        Assert.Null(result.Status.LastTareAt);
        Assert.Null(result.Status.TimeSynced);
        Assert.Null(result.Status.DeviceTimestamp);
        Assert.Equal(CloudEventFixtures.EnqueuedAt, result.Status.LastSeenAt);
    }

    [Theory]
    [InlineData("0.1.0")]
    [InlineData("0.1.0+sim")]
    [InlineData("0.1.0-beta.1")]
    public void Online_status_accepts_full_semver_fw(string firmware)
    {
        var payload =
            $$"""{"online":true,"ts":1765890060000,"fw":"{{firmware}}","uptime_s":3600,"rssi":-61,"cal_factor":-7050.0,"last_tare_ts":1765886400000,"time_synced":true}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Status, result.Outcome);
        Assert.NotNull(result.Status);
        Assert.Equal(firmware, result.Status.Firmware);
    }

    [Theory]
    [InlineData("1.2.3garbage")]
    [InlineData("sim-0.1.0")]
    public void Online_status_rejects_non_semver_fw(string firmware)
    {
        var payload =
            $$"""{"online":true,"ts":1765890060000,"fw":"{{firmware}}","uptime_s":3600,"rssi":-61,"cal_factor":-7050.0,"last_tare_ts":1765886400000,"time_synced":true}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Status);
    }

    [Fact]
    public void Online_true_missing_fw_is_invalid()
    {
        var payload =
            """{"online":true,"ts":1765890060000,"uptime_s":3600,"rssi":-61,"cal_factor":-7050.0,"last_tare_ts":1765886400000,"time_synced":true}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Status);
    }

    [Fact]
    public void Status_unknown_fields_are_ignored()
    {
        var payload =
            """{"online":true,"ts":1765890060000,"fw":"0.1.0","uptime_s":3600,"rssi":-61,"cal_factor":-7050.0,"last_tare_ts":1765886400000,"time_synced":true,"extra":"ignored"}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(payload),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Status, result.Outcome);
        Assert.NotNull(result.Status);
        Assert.Equal("0.1.0", result.Status.Firmware);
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

    [Fact]
    public void Telemetry_subject_with_feeder_01_is_valid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(subject: "feeder/feeder-01/telemetry"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Reading, result.Outcome);
        Assert.NotNull(result.Reading);
        Assert.Equal("feeder-01", result.Reading.Reading.DeviceId);
    }

    [Fact]
    public void Telemetry_subject_with_invalid_device_id_is_skipped_and_counted_as_invalid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(subject: "feeder/anything/telemetry"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Reading);
    }

    [Fact]
    public void Status_subject_with_feeder_01_is_valid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(subject: "feeder/feeder-01/status"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Status, result.Outcome);
        Assert.NotNull(result.Status);
        Assert.Equal("feeder-01", result.Status.DeviceId);
    }

    [Fact]
    public void Status_subject_with_invalid_device_id_is_skipped_and_counted_as_invalid()
    {
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.StatusWithData(subject: "feeder/anything/status"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.Status);
    }

    [Fact]
    public void Tare_result_subject_with_feeder_01_is_valid()
    {
        var payload = """{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":true,"ts":1765890005000}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload, "feeder/feeder-01/cmd/tare/result"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.TareResult, result.Outcome);
        Assert.NotNull(result.TareResult);
        Assert.Equal("feeder-01", result.TareResult.DeviceId);
    }

    [Fact]
    public void Tare_result_subject_with_invalid_device_id_is_skipped_and_counted_as_invalid()
    {
        var payload = """{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","ok":true,"ts":1765890005000}""";
        var result = TelemetryEventMapper.Map(
            CloudEventFixtures.TelemetryWithData(payload, "feeder/anything/cmd/tare/result"),
            CloudEventFixtures.EnqueuedAt);

        Assert.Equal(TelemetryMapOutcome.Invalid, result.Outcome);
        Assert.Null(result.TareResult);
    }
}
