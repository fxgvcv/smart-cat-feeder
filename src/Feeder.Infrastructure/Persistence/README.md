# Persistence/

Azure SQL repositories that implement Application read/write ports.

Database access lives here (shared by ingestion and MCP via DI).

## What is implemented

- `FeederDbContext` and EF Core SQL Server mappings for `Readings`, `Meals`, `Refills`, and `DetectorStates`
- Initial migration `InitialCreate` under `Migrations/`
- `IReadingRepository`: `Add` buffers readings. `SaveChangesAsync` queries existing `(DeviceId, Timestamp)` keys, skips keys already tracked in the context from a previous execution-strategy attempt, inserts only the missing ones, and deduplicates the buffer. Adding a reading that already exists is a no-op.
- `IFeedingEventRepository`: `Meal` → `Meals`, `Refill` → `Refills`
- `IMealReadRepository`: `AsNoTracking` list of meals for one device with `StartedAt` in `[fromUtc, toUtc)`, ordered by `StartedAt`, using the `(DeviceId, StartedAt)` index
- `IDetectorStateRepository`: `DetectorSnapshot` JSON in `StateJson`, plus `LastReadingAt` and `RowVersion`
- `IUnitOfWork`: one `SaveChangesAsync` is one SQL transaction. The existing-key lookup, `SaveChanges`, and commit run inside `Database.CreateExecutionStrategy().ExecuteAsync(...)` so they work with `EnableRetryOnFailure`.
- `AddFeederInfrastructure` registers the context with `EnableRetryOnFailure` and the scoped ports
- `FeederDbContextFactory` for `dotnet ef`

Detector-state concurrency uses `RowVersion`. A conflict surfaces as `DbUpdateConcurrencyException`. Transient SQL failures are retried by EF Core. If they still fail, the caller throws and Event Hubs retries the batch.

Register with `services.AddFeederInfrastructure(connectionString)`.
