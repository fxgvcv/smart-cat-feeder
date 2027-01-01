# Feeder.Functions.Ingestion.Tests

Maps MQTT-routed CloudEvents and checks that a mixed Event Hubs batch sends only valid telemetry readings to `ProcessTelemetryBatch`. Also checks that `IngestTelemetry.Run` has infinite exponential backoff retry.
