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

No classes created yet.
