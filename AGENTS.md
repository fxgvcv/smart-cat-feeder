# AGENTS.md — Smart Cat Feeder

Context for agents (Cursor and similar) working in this monorepo.

## What this is

Solo portfolio project: a smart scale (HX711 + ESP32) publishes weight via MQTT to Azure Event Grid; Event Hubs feeds the ingestion Function; Azure SQL stores state; MCP (Container Apps) exposes read tools and triggers tare through the Commands Function. Until hardware arrives, the .NET simulator stands in for the ESP32.

## Layout

- `firmware/` — ESP32 (Arduino C++)
- `simulator/` — MQTT simulator in .NET
- `contracts/` — source of truth for the MQTT contract
- `src/Feeder.Domain` — pure rules (no Azure)
- `src/Feeder.Application` — use cases and ports
- `src/Feeder.Infrastructure` — SQL, MQTT, clock
- `src/Feeder.Functions.*` and `Feeder.Mcp` — entry points
- `tests/` — domain, application, integration, architecture
- `db/migrations/` — Azure SQL schema
- `infra/` — Bicep
- `docs/adr/` — architecture decisions

## Ground rules

1. **Contract:** `contracts/` is the source of truth. Any change follows the versioning rules in `contracts/README.md` (optional field/new topic = v1; breaking change = v2 with `"v": 2`).
2. **Clean Architecture:** business rules in `Feeder.Domain`; use cases and ports in `Feeder.Application`; technology in `Feeder.Infrastructure`; entries only call use cases (Infrastructure only for DI registration).
3. **Secrets:** never in the repository (`secrets.h`, certificates, connection strings, `.env`, `local.settings.json`). No passwords are exposed in the repository.
4. **Language:** code names, commits, and documentation in English.
5. **This phase:** structure and contracts only — no application code, workflow YAML, or Azure resources until a task asks for them.

See `.cursor/rules/` for area-specific rules (firmware, .NET, infra, contracts).
