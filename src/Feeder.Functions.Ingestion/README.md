# Feeder.Functions.Ingestion

Azure Function (.NET isolado) de ingestão.

## Responsabilidade

- Trigger: Event Hubs (lotes)
- Separar mensagens pelo tópico (`telemetry` ou `status`, e resultado de tara)
- Chamar `ProcessTelemetryBatch`, `ProcessDeviceStatus` ou `HandleTareResult`
- Registrar DI apontando para `Feeder.Infrastructure`

É a única entrada que **grava** telemetria interpretada no SQL.

Sem projeto `.csproj` ainda.
