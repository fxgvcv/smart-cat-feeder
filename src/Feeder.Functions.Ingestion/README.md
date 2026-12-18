# Feeder.Functions.Ingestion

Ingestion Azure Function (.NET isolated).

## Responsibility

- Trigger: Event Hubs (batches)
- Split messages by topic (`telemetry` or `status`, and tare result)
- Call `ProcessTelemetryBatch`, `ProcessDeviceStatus`, or `HandleTareResult`
- Register DI pointing at `Feeder.Infrastructure`

This is the only entry that **writes** interpreted telemetry to SQL.

No `.csproj` yet.
