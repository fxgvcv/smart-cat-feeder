# ADRs — architecture decisions

List of decisions already taken. Each item should become a formal ADR later.

## Decisions taken

1. **Event Grid MQTT** instead of IoT Hub
2. **Event Hubs** as a buffer between Event Grid and the ingestion Function
3. **Azure SQL** instead of NoSQL, because queries are aggregations
4. **Monorepo**
5. **Two Function Apps** (ingestion and commands)
6. **Commands Function as MQTT client** (chosen for the challenge; alternative: Event Grid HTTP Publish, in preview)
7. **MCP on Container Apps with Docker** (chosen to practice Docker; alternative: Functions)
8. **Bicep** as IaC
9. **Clean Architecture** for the .NET backend (Domain, Application, Infrastructure, and entries)
10. **Git branching — dual-trunk TBD** with `trunk/cloud`, `trunk/firmware`, and product integration on `main` — see [`0010-git-branching-strategy.md`](0010-git-branching-strategy.md)

## Formal ADRs

| ADR | Title |
|---|---|
| [0010](0010-git-branching-strategy.md) | Git branching — dual-trunk TBD with product integration |

## Decided in implementation (formal ADRs still pending)

- Persistence uses EF Core, not Dapper
- Detector state is stored in SQL, one row per device, JSON plus `RowVersion`, in the same transaction as meals
- Integration tests use Testcontainers with a real SQL Server
- Tests use xUnit `Assert`

## Open (do not decide yet)

- .NET MQTT client library
