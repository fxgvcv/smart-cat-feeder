# tests/

.NET backend tests.

| Project | Focus |
|---|---|
| `Feeder.Domain.Tests` | Pure rules, no mocks |
| `Feeder.Application.Tests` | Use cases with port fakes |
| `Feeder.Infrastructure.IntegrationTests` | Real SQL Server in Testcontainers |
| `Feeder.Architecture.Tests` | Fail the build if the Clean Architecture dependency rule is broken |
| `Feeder.Functions.Ingestion.Tests` | CloudEvent mapping and telemetry batch ingestion |
| `Feeder.Mcp.Tests` | MCP `get_device_status` and `get_meals` tool logic and Streamable HTTP protocol |
| `LocalEventGrid.Tests` | Local Event Grid envelope and topic-space rules |

Domain, Application, Architecture, Infrastructure SQL integration, ingestion Function tests, MCP tests, and local Event Grid tests are implemented. MQTT container tests are not.
