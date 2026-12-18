# Smart Cat Feeder

Balança inteligente para a tigela de ração de um gato. Projeto de portfólio: a célula de carga (HX711) no ESP32 publica peso por MQTT; a nuvem Azure interpreta refeições, reabastecimentos e status; um servidor MCP expõe tools de consulta e comando de tara.

## Arquitetura (visão geral)

- ESP32 (ou simulador .NET) → **Azure Event Grid** (MQTT broker)
- Event Grid → **Azure Event Hubs** (buffer)
- **Azure Function de ingestão** (.NET isolado) → valida contrato, detecta refeições/reabastecimentos, status online/offline → **Azure SQL**
- **Servidor MCP** (C#, Azure Container Apps) → só lê do SQL; tara via HTTP na Function de comandos
- **Function de comandos** → cliente MQTT no Event Grid → `cmd/tare`
- **Application Insights** + IaC em **Bicep** + CI/CD em GitHub Actions

## Clean Architecture (backend .NET)

| Camada | Projeto | Responsabilidade | Pode depender de |
|---|---|---|---|
| Domínio | `Feeder.Domain` | Entidades, VOs e regras de refeição, reabastecimento e status | nada |
| Aplicação | `Feeder.Application` | Casos de uso, consultas das tools e portas | Domínio |
| Infraestrutura | `Feeder.Infrastructure` | SQL, MQTT, relógio (implementa as portas) | Aplicação e Domínio |
| Entrada | Functions e MCP | Triggers/tools → casos de uso; DI | Aplicação; Infra só no registro de DI |

A lógica de negócio mora no Domínio; os casos de uso na Aplicação. Functions e MCP são só pontos de entrada. Só a ingestão grava telemetria interpretada; o MCP lê pelas consultas da Aplicação e zera pela Function de comandos.

## Estrutura do repositório

```
firmware/                 # ESP32 (Arduino C++)
simulator/                # simulador do ESP32 em .NET
contracts/                # contrato MQTT (JSON Schema + AsyncAPI)
src/
  Feeder.Domain/
  Feeder.Application/
  Feeder.Infrastructure/
  Feeder.Functions.Ingestion/
  Feeder.Functions.Commands/
  Feeder.Mcp/
tests/
db/migrations/
infra/
docs/adr/
.github/workflows/
.cursor/rules/
AGENTS.md
```

## Status

Estrutura criada; nada implementado.
