# Smart Cat Feeder

Smart scale for a cat food bowl. Portfolio project: an HX711 load cell on an ESP32 publishes weight over MQTT; Azure cloud interprets meals, refills, and device status; an MCP server exposes query tools and a tare command.

## Architecture (overview)

- ESP32 (or .NET simulator) → **Azure Event Grid** (MQTT broker)
- Event Grid → **Azure Event Hubs** (buffer)
- **Ingestion Azure Function** (.NET isolated) → validates the contract, detects meals/refills, online/offline status → **Azure SQL**
- **MCP server** (C#, Azure Container Apps) → read-only SQL access; tare via HTTP to the Commands Function
- **Commands Function** → MQTT client on Event Grid → `cmd/tare`
- **Application Insights** + IaC in **Bicep** + CI/CD in GitHub Actions

## Clean Architecture (.NET backend)

| Layer | Project | Responsibility | May depend on |
|---|---|---|---|
| Domain | `Feeder.Domain` | Entities, value objects, and meal/refill/status rules | nothing |
| Application | `Feeder.Application` | Use cases, tool queries, and ports | Domain |
| Infrastructure | `Feeder.Infrastructure` | SQL, MQTT, clock (implements ports) | Application and Domain |
| Entry | Functions and MCP | Triggers/tools → use cases; DI | Application; Infrastructure only for DI registration |

Business logic lives in Domain; use cases live in Application. Functions and MCP are entry points only. Only ingestion writes interpreted telemetry; MCP reads through Application queries and tares via the Commands Function.

## Repository layout

```
firmware/                 # ESP32 (Arduino C++)
simulator/                # ESP32 simulator in .NET
contracts/                # MQTT contract (JSON Schema + AsyncAPI)
src/
  Feeder.Domain/
  Feeder.Application/
  Feeder.Infrastructure/
  Feeder.Functions.Ingestion/
  Feeder.Functions.Commands/
  Feeder.Mcp/
tests/
tools/local-event-grid/   # Local MQTT broker that imitates Event Grid routing
local/                    # docker-compose for Azurite, Event Hubs emulator, SQL Server
db/migrations/
infra/
docs/adr/
docs/local-development.md
.github/workflows/
.cursor/rules/
AGENTS.md
```

## Git flow

Trunk Based Development with two area trunks and one product line: day-to-day work lands on `trunk/cloud` or `trunk/firmware` via short-lived `feature/<name>` / `bugfix/<name>` branches; `main` holds the integrated product baseline. Details: [`docs/adr/0010-git-branching-strategy.md`](docs/adr/0010-git-branching-strategy.md).

## Local development

Run MQTT → local Event Grid → Event Hubs emulator → Ingestion Function → SQL Server on a developer machine: [`docs/local-development.md`](docs/local-development.md).

## Status

Structure created; nothing implemented yet.
