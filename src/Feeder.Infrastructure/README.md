# Feeder.Infrastructure

Adapters that implement `Feeder.Application` ports. May depend on Application and Domain.

## Folders

| Folder | Contents |
|---|---|
| `Persistence/` | Azure SQL repositories (EF Core) |
| `Messaging/` | Event Grid MQTT client (publishes `cmd/tare`) |
| `Commands/` | HTTP client for the Commands Function tare endpoint |
| `Time/` | `SystemClock` (`IClock`) |
| `Hosting/` | Shared configuration binding, startup warnings, and time zone for entry projects |

Prefer managed identity for Azure connections. Persistence uses EF Core. MQTT uses MQTTnet.

SQL persistence, `MqttTareCommandPublisher`, and `HttpCommandsTareClient` are implemented. The clock is not.

`AddFeederInfrastructure(services, connectionString)` registers the DbContext, ingestion write ports, `IMealReadRepository`, and `ITareRequestRepository` as scoped services.
`AddFeederMqttTarePublisher` registers the Commands MQTT client (`feeder-commands`).
