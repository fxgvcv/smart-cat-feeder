# Feeder.Functions.Ingestion

Ingestion Azure Function (.NET isolated worker on Flex Consumption).

## Responsibility

- Trigger: Event Hubs `feeder-telemetry`, consumer group `ingestion`, batch of `EventData`
- Connection: identity-based `EventHubConnection__fullyQualifiedNamespace` in the cloud (no keys)
- Map MQTT-routed CloudEvents with `TelemetryEventMapper`
- Call `ProcessTelemetryBatch` once with the valid readings of the batch
- Register `AddFeederInfrastructure` with `ConnectionStrings:FeederSql`

This is the only entry that **writes** interpreted telemetry to SQL.

Status is stored through `RecordDeviceStatus`. `cmd/tare/result` is mapped to `HandleTareResult`. Invalid tare results are skipped and counted; they never fail the batch. Optional telemetry `last_tare_ts` is mapped onto `WeightReading`.

## Local settings

Copy [`local.settings.json.example`](local.settings.json.example) to `local.settings.json` for local runs. The example targets the docker-compose environment: Event Hubs emulator connection string, Azurite (`UseDevelopmentStorage=true`), and local SQL Server with a `<password>` placeholder. `local.settings.json` is gitignored.

The cloud keeps identity-based settings (`EventHubConnection__fullyQualifiedNamespace` and Azure SQL managed identity). Those values are configured by Bicep in Slice 6, not by this example file.

See [`docs/local-development.md`](../../docs/local-development.md).
