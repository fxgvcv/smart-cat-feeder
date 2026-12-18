# Feeder.Domain

Backend core. Depends on nothing (not Azure, not Application).

## Responsibility

Entities, value objects, and rules for meals, refills, and device status.

## Business rules (documentation only; no code)

- **Meal:** drop of 3 g or more that stabilizes; ends after 60 s of stable weight; records start, end, and grams.
- **Refill:** rise of 3 g or more.
- **Offline:** Last Will received (`online: false`), or **two missed status heartbeats** — with status published every **5 minutes**, that equals **10 minutes** without status.

## Folders

| Folder | Planned contents |
|---|---|
| `Entities/` | Reading, Meal, Refill, Device |
| `ValueObjects/` | DeviceId, Weight, RequestId |
| `Services/` | MealDetector, DeviceStatusEvaluator |
| `Events/` | MealDetected, RefillDetected, DeviceWentOffline |

No classes created yet.
