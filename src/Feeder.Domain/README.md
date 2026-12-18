# Feeder.Domain

Núcleo do backend. Não depende de nada (nem de Azure, nem de Application).

## Responsabilidade

Entidades, objetos de valor e regras de refeição, reabastecimento e status do dispositivo.

## Regras de negócio (documentação; sem código)

- **Refeição:** queda de 3 g ou mais que se estabiliza; termina depois de 60 s de peso estável; registra início, fim e gramas consumidas.
- **Reabastecimento:** subida de 3 g ou mais.
- **Offline:** Last Will recebido (`online: false`), ou **dois heartbeats de status perdidos** — com publicação de status a cada **5 minutos**, isso equivale a **10 minutos** sem status.

## Pastas

| Pasta | Conteúdo previsto |
|---|---|
| `Entities/` | Reading, Meal, Refill, Device |
| `ValueObjects/` | DeviceId, Weight, RequestId |
| `Services/` | MealDetector, DeviceStatusEvaluator |
| `Events/` | MealDetected, RefillDetected, DeviceWentOffline |

Nenhuma classe criada ainda.
