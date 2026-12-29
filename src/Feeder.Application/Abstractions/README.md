# Abstractions/

Ports (interfaces) for Infrastructure to implement:

- `IDetectorStateRepository` — load and save detector snapshot plus `LastReadingAt` per device
- `IReadingRepository` — store a reading with `EnqueuedAt` and `IsClockSuspect`. `Add` must be idempotent on `(DeviceId, Timestamp)`: adding a reading that already exists is a no-op, not an error. Clock-suspect readings never advance `LastReadingAt`, so a redelivered batch stores them again.
- `IFeedingEventRepository` — store a meal or refill
- `IDeviceStatusRepository` — load and upsert the last status message per device
- `IMealReadRepository` — list meals for one device with `StartedAt` in `[fromUtc, toUtc)`, ordered by `StartedAt`
- `IUnitOfWork` — commit one device's writes together
- `ITareRequestRepository` — load, add, and update tare requests
- `ITareCommandPublisher` — publish `cmd/tare` for a device and request id
- `ICommandsTareClient` — POST the Commands Function tare endpoint and return `request_id`
- Planned: `IDeviceRepository`, `IClock`

Concurrency (`RowVersion`) is an Infrastructure detail and is not modeled here.
