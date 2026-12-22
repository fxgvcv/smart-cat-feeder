# Ingestion/

Ingestion use cases:

- `ProcessTelemetryBatch` — per device: skip redelivery, flag clock-suspect readings, detect meals/refills, persist snapshot and events in one unit of work. A fully redelivered batch stores nothing and skips Save and SaveChangesAsync.
- `RecordDeviceStatus` — stores the last status when Event Hubs `EnqueuedAt` is newer than the stored `LastSeenAt` (older/equal ignored; redelivery-safe). Presence is evaluated at query time, not stored.
- `HandleTareResult` — process `cmd/tare/result` arriving through ingestion (not implemented yet)

Flow: Event Hubs → ingestion Function → these use cases → repositories.
