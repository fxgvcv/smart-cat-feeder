# tests/

.NET backend tests.

| Project | Focus |
|---|---|
| `Feeder.Domain.Tests` | Pure rules, no mocks |
| `Feeder.Application.Tests` | Use cases with port fakes |
| `Feeder.Infrastructure.IntegrationTests` | Real SQL and MQTT in containers |
| `Feeder.Architecture.Tests` | Fail the build if the Clean Architecture dependency rule is broken |

No tests implemented yet.
