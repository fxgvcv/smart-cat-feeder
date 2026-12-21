# Ingestion/

Ingestion use cases. Planned:

- `ProcessTelemetryBatch` — per device: skip redelivery, flag clock-suspect readings, detect meals/refills, persist snapshot and events in one unit of work. A fully redelivered batch stores nothing and skips Save and SaveChangesAsync.
- `ProcessDeviceStatus` — update online/offline (status every 5 min; offline after 2 missed / 10 min or Last Will)
- `HandleTareResult` — process `cmd/tare/result` arriving through ingestion

Flow: Event Hubs → ingestion Function → these use cases → repositories.

`ProcessDeviceStatus` and `HandleTareResult` are not implemented yet.
