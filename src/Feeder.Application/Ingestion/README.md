# Ingestion/

Ingestion use cases:

- `ProcessTelemetryBatch` — per device: skip redelivery, flag clock-suspect readings, detect meals/refills, persist snapshot and events in one unit of work. A fully redelivered batch stores nothing and skips Save and SaveChangesAsync.
- `RecordDeviceStatus` — stores the last status when Event Hubs `EnqueuedAt` is newer than the stored `LastSeenAt` (older/equal ignored; redelivery-safe). A Last Will after a stored status keeps firmware, RSSI, uptime, calibration, last tare, time synced, and device timestamp, and updates only `IsLastWill` and `LastSeenAt`. A Last Will for a never-seen device stores null informative fields. Presence is evaluated at query time, not stored.
- `HandleTareResult` — process `cmd/tare/result` arriving through ingestion. Unknown request id or device mismatch is ignored. An already completed request is ignored (redelivery-safe).

Flow: Event Hubs → ingestion Function → these use cases → repositories.
