# Abstractions/

Ports (interfaces) for Infrastructure to implement. Planned:

- `IDetectorStateRepository` — load and save detector snapshot plus `LastReadingAt` per device
- `IReadingRepository` — store a reading with `EnqueuedAt` and `IsClockSuspect`
- `IFeedingEventRepository` — store a meal or refill
- `IUnitOfWork` — commit one device's writes together
- `IMealRepository`
- `IDeviceRepository`
- `ITareRequestRepository`
- `ITareCommandPublisher`
- `IClock`

Concurrency (`RowVersion`) is an Infrastructure detail and is not modeled here.
