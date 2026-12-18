# Ingestion/

Casos de uso de ingestão. Previstos:

- `ProcessTelemetryBatch` — valida contrato, detecta refeições/reabastecimentos, persiste
- `ProcessDeviceStatus` — atualiza online/offline (status a cada 5 min; offline após 2 perdidos / 10 min ou Last Will)
- `HandleTareResult` — processa `cmd/tare/result` vindo pela ingestão

Fluxo: Event Hubs → Function de ingestão → estes casos de uso → repositórios.

Sem classes ainda.
