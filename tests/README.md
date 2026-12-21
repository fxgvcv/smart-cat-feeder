# tests/

.NET backend tests.

| Project | Focus |
|---|---|
| `Feeder.Domain.Tests` | Pure rules, no mocks |
| `Feeder.Application.Tests` | Use cases with port fakes |
| `Feeder.Infrastructure.IntegrationTests` | Real SQL Server in Testcontainers |
| `Feeder.Architecture.Tests` | Fail the build if the Clean Architecture dependency rule is broken |

Domain, Application, Architecture, and Infrastructure SQL integration tests are implemented. MQTT container tests are not.
