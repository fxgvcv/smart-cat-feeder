# Feeder.Application

Use cases and ports. Depends only on `Feeder.Domain`.

## Responsibility

Orchestrate ingestion, commands, and MCP tool queries without knowing concrete Azure SQL or MQTT.

## Folders

| Folder | Planned contents |
|---|---|
| `Abstractions/` | Ports: repositories, tare publisher, clock |
| `Ingestion/` | ProcessTelemetryBatch, ProcessDeviceStatus, HandleTareResult |
| `Commands/` | RequestTare |
| `Queries/` | MCP tool queries |

`ProcessTelemetryBatch`, presence, `GetMeals`, `RequestTare`, `HandleTareResult`, `GetTareRequest`, and `TareScale` are implemented. Other use cases are not.

## Persistence requirements for Infrastructure

`IReadingRepository.Add` must be idempotent on `(DeviceId, Timestamp)`. Adding a reading that already exists is a no-op, not an error. Clock-suspect readings never advance `LastReadingAt`, so a redelivered batch stores them again. With the unique key planned for PR 1.3, a non-idempotent insert would fail the transaction on every retry.
