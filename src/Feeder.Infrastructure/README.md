# Feeder.Infrastructure

Adapters that implement `Feeder.Application` ports. May depend on Application and Domain.

## Folders

| Folder | Contents |
|---|---|
| `Persistence/` | Azure SQL repositories (EF Core) |
| `Messaging/` | Event Grid MQTT client (publishes `cmd/tare`) |
| `Time/` | `SystemClock` (`IClock`) |

Prefer managed identity for Azure connections. Persistence uses EF Core. The MQTT library is still open.

SQL persistence is implemented. Messaging and the clock are not.

`AddFeederInfrastructure(services, connectionString)` registers the DbContext, ingestion write ports, and `IMealReadRepository` as scoped services.
