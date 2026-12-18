# Feeder.Infrastructure

Adapters that implement `Feeder.Application` ports. May depend on Application and Domain.

## Folders

| Folder | Planned contents |
|---|---|
| `Persistence/` | Azure SQL repositories |
| `Messaging/` | Event Grid MQTT client (publishes `cmd/tare`) |
| `Time/` | `SystemClock` (`IClock`) |

Prefer managed identity for Azure connections. EF Core vs Dapper and MQTT library still open.

Nothing implemented yet.
