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

## Failures, retries, and skipped messages

The Event Hubs trigger checkpoints a batch when the function returns, including when it throws. `IngestTelemetry` therefore uses `[ExponentialBackoffRetry(-1, "00:00:04", "00:15:00")]`. With that policy the host holds the checkpoint until the execution succeeds, backing off from 4 seconds to 15 minutes and retrying without a maximum count. See [Azure Functions retry policies](https://learn.microsoft.com/azure/azure-functions/functions-bindings-error-pages#retry-policies) and [reliable Event Hubs processing](https://learn.microsoft.com/azure/azure-functions/functions-reliable-event-processing).

Transient failures such as an Azure SQL outage must throw out of the function. Swallowing them would complete the invocation, the trigger would checkpoint, and that batch would be lost. Retrying is safe because reading inserts are idempotent on `(DeviceId, Timestamp)` and the rest of the write path is idempotent as well.

Invalid CloudEvents and malformed payloads are skipped, logged, and counted. They are not thrown. A poison message must not fail the batch: an infinite retry on a permanently invalid event would block that partition forever.

## Local settings

Copy [`local.settings.json.example`](local.settings.json.example) to `local.settings.json` for local runs. The example targets the docker-compose environment: Event Hubs emulator connection string, Azurite (`UseDevelopmentStorage=true`), and local SQL Server with a `<password>` placeholder. `local.settings.json` is gitignored.

The cloud keeps identity-based settings (`EventHubConnection__fullyQualifiedNamespace` and Azure SQL managed identity). Those values are configured by Bicep in Slice 6, not by this example file.

See [`docs/local-development.md`](../../docs/local-development.md).
