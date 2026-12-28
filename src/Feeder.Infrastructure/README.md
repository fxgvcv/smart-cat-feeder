# Feeder.Infrastructure

Adapters that implement `Feeder.Application` ports. May depend on Application and Domain.

## Folders

| Folder | Contents |
|---|---|
| `Persistence/` | Azure SQL repositories (EF Core) |
| `Messaging/` | Event Grid MQTT client (publishes `cmd/tare`) |
| `Time/` | `SystemClock` (`IClock`) |

Prefer managed identity for Azure connections. Persistence uses EF Core. MQTT uses MQTTnet.

SQL persistence and `MqttTareCommandPublisher` are implemented. The clock is not.

`AddFeederInfrastructure(services, connectionString)` registers the DbContext, ingestion write ports, `IMealReadRepository`, and `ITareRequestRepository` as scoped services.
`AddFeederMqttTarePublisher` registers the Commands MQTT client (`feeder-commands`).
