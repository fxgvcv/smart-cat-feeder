# Feeder.Domain

Backend core. Depends on nothing (not Azure, not Application).

## Responsibility

Entities, value objects, and rules for meals, refills, and device status.

## Meal and refill detection (v1)

`MealDetector` is one instance per device. Time comes only from reading timestamps. `DetectionThresholds` defaults:

| Name | Default |
|---|---|
| `MealMinDropGrams` | 5 |
| `RefillMinIncreaseGrams` | 5 |
| `MealEndStableSeconds` | 60 |
| `DeviceMinChangeGrams` | 3 (telemetry send threshold) |

Rules:

- Only stable readings move the detector. Unstable readings are ignored.
- A meal starts when a stable reading is at least 5 g below the last stable baseline. Further stable drops extend an open meal.
- A meal closes when a stable reading arrives at least 60 s after the last drop and differs from the current weight by less than 3 g. Consumed grams = weight at start − weight at end. There is no timer.
- A refill is a stable reading at least 5 g above the baseline. If a meal is open, it closes first using the last stable weight before the increase, then the refill is emitted.
- Changes below 5 g emit no event; the baseline moves to the new stable weight.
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
