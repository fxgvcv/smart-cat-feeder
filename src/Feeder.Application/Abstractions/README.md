# Abstractions/

Ports (interfaces) for Infrastructure to implement. Planned:

- `IDetectorStateRepository` — load and save detector snapshot plus `LastReadingAt` per device
- `IReadingRepository` — store a reading with `EnqueuedAt` and `IsClockSuspect`. `Add` must be idempotent on `(DeviceId, Timestamp)`: adding a reading that already exists is a no-op, not an error. Clock-suspect readings never advance `LastReadingAt`, so a redelivered batch stores them again.
- `IFeedingEventRepository` — store a meal or refill
- `IUnitOfWork` — commit one device's writes together
- `IMealRepository`
- `IDeviceRepository`
- `ITareRequestRepository`
- `ITareCommandPublisher`
- `IClock`

Concurrency (`RowVersion`) is an Infrastructure detail and is not modeled here.
