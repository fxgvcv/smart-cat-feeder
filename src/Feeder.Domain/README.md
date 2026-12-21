# Feeder.Domain

Backend core. Depends on nothing (not Azure, not Application).

## Responsibility

Entities, value objects, and rules for meals, refills, and device status.

## Meal and refill detection (v1)

`MealDetector` is one instance per device. Time comes only from reading timestamps. The detector keeps stable readings from the last `WindowSeconds`. `DetectionThresholds` defaults:

| Name | Default |
|---|---|
| `MealMinDropGrams` | 5 |
| `RefillMinIncreaseGrams` | 5 |
| `NoiseGrams` | 3 |
| `WindowSeconds` | 300 |

Rules:

- Only stable readings count. Unstable readings are ignored.
- A meal opens when the current weight is at least 5 g below the highest stable weight in the window. `StartedAt` is that highest reading's timestamp; start weight is that weight.
- While a meal is open, a stable reading at least 3 g below the lowest weight so far in the meal is a new drop. Smaller differences are noise.
- A meal closes on the first stable reading at least 300 s after the last drop. `ConsumedGrams` = start weight − lowest weight in the meal.
- A refill is a stable reading at least 5 g above the lowest stable weight in the window. If a meal is open, it closes first with `EndedAt` = refill timestamp, then the refill is emitted.
- After a meal closes or a refill happens, the window resets to the current reading.
- A reading for another device, or with a timestamp older than the last processed one, is rejected with `ArgumentException`.

Device status (offline) is not implemented in this layer yet:

- Last Will received (`online: false`), or **two missed status heartbeats** — with status published every **5 minutes**, that equals **10 minutes** without status.

## Folders

| Folder | Contents |
|---|---|
| `Entities/` | `WeightReading` |
| `ValueObjects/` | Planned: `DeviceId`, `Weight`, `RequestId` |
| `Services/` | `MealDetector`, `DetectionThresholds` |
| `Events/` | `FeedingEvent` (`Meal`, `Refill`) |
