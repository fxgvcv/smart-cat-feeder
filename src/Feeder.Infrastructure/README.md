# Feeder.Infrastructure

Adaptadores que implementam as portas de `Feeder.Application`. Pode depender de Application e Domain.

## Pastas

| Pasta | Conteúdo previsto |
|---|---|
| `Persistence/` | Repositórios Azure SQL |
| `Messaging/` | Cliente MQTT do Event Grid (publica `cmd/tare`) |
| `Time/` | `SystemClock` (`IClock`) |

Preferir identidade gerenciada nas conexões Azure. Escolha EF Core vs Dapper e biblioteca MQTT ainda em aberto.

Nenhuma implementação ainda.
