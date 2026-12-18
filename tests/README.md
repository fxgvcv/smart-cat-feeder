# tests/

Testes do backend .NET.

| Projeto | Foco |
|---|---|
| `Feeder.Domain.Tests` | Regras puras, sem mocks |
| `Feeder.Application.Tests` | Casos de uso com fakes das portas |
| `Feeder.Infrastructure.IntegrationTests` | SQL e MQTT reais em container |
| `Feeder.Architecture.Tests` | Falha o build se a regra de dependência Clean Architecture for quebrada |

Nenhum teste implementado ainda.
