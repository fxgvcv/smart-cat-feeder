# Feeder.Functions.Ingestion

Ingestion Azure Function (.NET isolated worker on Flex Consumption).

## Responsibility

- Trigger: Event Hubs `feeder-telemetry`, consumer group `ingestion`, batch of `EventData`
- Connection: identity-based `EventHubConnection__fullyQualifiedNamespace` (no keys)
- Map MQTT-routed CloudEvents with `TelemetryEventMapper`
- Call `ProcessTelemetryBatch` once with the valid readings of the batch
- Register `AddFeederInfrastructure` with `ConnectionStrings:FeederSql`

This is the only entry that **writes** interpreted telemetry to SQL.

`ProcessDeviceStatus` and `HandleTareResult` are not handled in this function yet. Status and `cmd/tare/result` subjects are skipped.

Copy [`local.settings.json.example`](local.settings.json.example) to `local.settings.json` for local runs. Use placeholders only; `local.settings.json` is gitignored.
