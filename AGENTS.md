# AGENTS.md — Smart Cat Feeder

Context for agents (Cursor and similar) working in this monorepo.

## What this is

Solo portfolio project: a smart scale (HX711 + ESP32) publishes weight via MQTT to Azure Event Grid; Event Hubs feeds the ingestion Function; Azure SQL stores state; MCP (Container Apps) exposes read tools and triggers tare through the Commands Function. Until hardware arrives, the .NET simulator stands in for the ESP32.

## Layout

- `firmware/` — ESP32 (Arduino C++)
- `simulator/` — MQTT simulator in .NET
- `tools/` — local Event Grid (MQTT broker for local development)
- `contracts/` — source of truth for the MQTT contract
- `src/Feeder.Domain` — pure rules (no Azure)
- `src/Feeder.Application` — use cases and ports
- `src/Feeder.Infrastructure` — SQL, MQTT, clock, shared hosting helpers
- `src/Feeder.Infrastructure/Persistence/Migrations/` — EF Core migrations
- `src/Feeder.Functions.*` and `Feeder.Mcp` — entry points
- `tests/` — domain, application, integration, architecture
- `local/` — docker-compose environment for local runs
- `db/migrations/` — Azure SQL notes and Entra identity scripts (not EF schema)
- `infra/` — Bicep
- `docs/adr/` — architecture decisions
- `docs/local-development.md` — how to run the local stack

## Ground rules

1. **Contract:** `contracts/` is the source of truth. Any change follows the versioning rules in `contracts/README.md` (optional field/new topic = v1; breaking change = v2 with `"v": 2`).
2. **Clean Architecture:** business rules in `Feeder.Domain`; use cases and ports in `Feeder.Application`; technology in `Feeder.Infrastructure`; entries only call use cases (Infrastructure only for DI registration).
3. **Secrets:** never in the repository (`secrets.h`, certificates, connection strings, `.env`, `local.settings.json`). No passwords are exposed in the repository.
4. **Language:** code names, commits, and documentation in English.
5. **Small PRs:** Work in small PRs, one slice step at a time; do not start the next step unless the task asks for it.
6. **Test integrity:** Never change test data, expected values, scenarios, configuration thresholds or assertions to make a
   failing test or an end-to-end result pass. If a test or result does not match what the task asked for,
   stop and report it under "What to review" as a possible bug, with the actual vs expected values.
   Changing a test is only allowed when the task explicitly changes the behavior it checks, and the PR
   must say so. Deleting an assertion counts as changing the test.
7. **Static analysis is input, not orders.** Do not restructure or rewrite working code only to silence a SonarQube, Snyk or analyzer finding (duplication, complexity, style). Fix a finding when it is a real bug, security issue or clear maintainability gain; otherwise leave the code and report the finding under "What to review" with a recommendation (fix, accept in the tool, or ignore), so the author decides.
8. **No copied classes between entry projects.** Code needed by more than one entry (Functions, MCP, simulator tools) goes to `Feeder.Infrastructure/Hosting` when it is about configuration or startup, or to `Feeder.Domain` when it is a business rule. Never copy a class into another project, and never rewrite a copy slightly to avoid duplication detection.

See `.cursor/rules/` for area-specific rules (firmware, .NET, infra, contracts).
