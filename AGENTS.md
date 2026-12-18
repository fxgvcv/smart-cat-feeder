# AGENTS.md — Smart Cat Feeder

Contexto para agentes (Cursor e similares) que trabalham neste monorepo.

## O que é

Portfólio de uma pessoa só: balança inteligente (HX711 + ESP32) publica peso via MQTT no Azure Event Grid; Event Hubs alimenta a Function de ingestão; Azure SQL guarda o estado; MCP (Container Apps) expõe tools de leitura e dispara tara via Function de comandos. Até o hardware chegar, o simulador .NET faz o papel do ESP32.

## Estrutura

- `firmware/` — ESP32 (Arduino C++)
- `simulator/` — simulador MQTT em .NET
- `contracts/` — fonte da verdade do contrato MQTT
- `src/Feeder.Domain` — regras puras (sem Azure)
- `src/Feeder.Application` — casos de uso e portas
- `src/Feeder.Infrastructure` — SQL, MQTT, relógio
- `src/Feeder.Functions.*` e `Feeder.Mcp` — entradas
- `tests/` — domínio, aplicação, integração, arquitetura
- `db/migrations/` — schema Azure SQL
- `infra/` — Bicep
- `docs/adr/` — decisões de arquitetura

## Regras gerais

1. **Contrato:** `contracts/` é a fonte da verdade. Qualquer mudança segue a regra de versionamento documentada em `contracts/README.md` (campo opcional/tópico novo = v1; breaking change = v2 com `"v": 2`).
2. **Clean Architecture:** negócio em `Feeder.Domain`; casos de uso e portas em `Feeder.Application`; tecnologia em `Feeder.Infrastructure`; entradas só chamam casos de uso (Infra só no registro de DI).
3. **Segredos:** nunca no repositório (`secrets.h`, certificados, connection strings, `.env`, `local.settings.json`).
4. **Idioma:** nomes de código e commits em inglês; documentação em português.
5. **Escopo desta fase:** estrutura e contratos apenas — sem implementação de código, workflows YAML, ou recursos Azure até uma tarefa pedir isso.

Consulte `.cursor/rules/` para regras por área (firmware, .NET, infra, contracts).
