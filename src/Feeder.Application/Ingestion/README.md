# Ingestion/

Ingestion use cases. Planned:

- `ProcessTelemetryBatch` — validate contract, detect meals/refills, persist
- `ProcessDeviceStatus` — update online/offline (status every 5 min; offline after 2 missed / 10 min or Last Will)
- `HandleTareResult` — process `cmd/tare/result` arriving through ingestion

Flow: Event Hubs → ingestion Function → these use cases → repositories.

No classes yet.
