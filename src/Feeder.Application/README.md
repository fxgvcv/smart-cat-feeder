# Feeder.Application

Casos de uso e portas. Depende apenas de `Feeder.Domain`.

## Responsabilidade

Orquestrar ingestão, comandos e consultas das tools MCP, sem conhecer Azure SQL nem MQTT concretos.

## Pastas

| Pasta | Conteúdo previsto |
|---|---|
| `Abstractions/` | Portas: repositórios, publisher de tara, relógio |
| `Ingestion/` | ProcessTelemetryBatch, ProcessDeviceStatus, HandleTareResult |
| `Commands/` | RequestTare |
| `Queries/` | Consultas das tools MCP |

Nenhuma classe criada ainda.
