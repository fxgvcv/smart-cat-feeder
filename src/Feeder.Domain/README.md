# Feeder.Domain

Backend core. Depends on nothing (not Azure, not Application).

## Responsibility

Entities, value objects, and rules for meals, refills, and device status.

## Detection rules

`MealDetector` is one instance per device. Time comes only from reading timestamps. There is no timer: a meal closes only when a later reading arrives.

Defaults:

| Threshold | Default | Meaning |
|---|---|---|
| Meal drop | 5 g | Current stable weight at least this far below the highest stable weight in the window opens a meal |
| Noise | 3 g | Variations below this amount are sensor noise |
| Refill rise | 5 g | Current stable weight at least this far above the lowest stable weight in the window is a refill |
| Window | 5 min | Sliding window length, and the idle time after the last drop that closes a meal |

Rules, as implemented:

1. Only stable readings count. Unstable readings are ignored and are not kept in the window.
2. The detector keeps the stable readings of the last 5 minutes, relative to the current reading's timestamp. The window includes the current reading. That window is the detector's reading history.
3. A meal opens when the current weight is at least 5 g below the highest stable weight in the window. `StartedAt` is that highest reading's timestamp; start weight is that weight. If several readings share the highest weight, `StartedAt` is the latest of them.
4. While a meal is open, a stable reading at least 3 g below the lowest weight so far in the meal is a new drop. It updates the meal lowest weight and the last-drop time. Smaller differences are noise and change nothing.
5. A meal closes on the first stable reading at least 5 minutes after the last drop. `EndedAt` is that reading's timestamp. `ConsumedGrams` = start weight − lowest weight in the meal. Noise on the closing reading does not change `ConsumedGrams`.
6. A refill happens when the current weight is at least 5 g above the lowest stable weight in the window. `AddedGrams` is that difference. If a meal is open, it closes first with `EndedAt` = refill timestamp, then the refill is emitted.
7. After a meal closes or a refill happens, the window resets to just the current reading, so the same drop or increase is not detected twice.
8. A reading for another device, or with a timestamp older than the last processed one, is rejected with `ArgumentException`. Ordering is the caller's job.

**Accepted loss:** two nibbles more than 5 minutes apart are not combined. Each 3 g drop is below the 5 g meal threshold, and the earlier high weight has already left the window, so no meal is emitted. That food is an accepted loss in v1. The same is true of slow 3 g drift with gaps longer than 5 minutes.

### Example: 10:00–10:09

Device `feeder-01`, defaults. Two 3 g nibbles 2 minutes apart become one 6 g meal because both still sit in the same 5-minute window with the 10:00 high weight. The meal then stays open until a reading 5 minutes after the last drop.

| Time | Reading | Window after the reading | State after | Events |
|---|---|---|---|---|
| 10:00 | 90.0 g stable | 90.0 | idle | none |
| 10:02 | 87.0 g stable | 90.0, 87.0 | 3 g below 90.0, below the 5 g meal threshold; idle | none |
| 10:04 | 84.0 g stable | 90.0, 87.0, 84.0 | 6 g below the highest weight 90.0 at 10:00; meal opens. Last drop 10:04, lowest 84.0 | none |
| 10:06 | 83.8 g stable | 90.0, 87.0, 84.0, 83.8 | 0.2 g below the meal lowest; noise, meal stays open | none |
| 10:08:59 | 84.0 g stable | 87.0, 84.0, 83.8, 84.0 (10:00 has left the window) | 4 min 59 s after last drop; meal stays open | none |
| 10:09 | 84.0 g stable | reset to 84.0 | 5 min after last drop; meal closes | `Meal(StartedAt=10:00, EndedAt=10:09, ConsumedGrams=6.0)` |

The window slides with the reading timestamps. It is not aligned to clock buckets such as 10:00–10:05 and 10:05–10:10, so nibbles at 10:04 and 10:06 still combine when the high weight is still inside the window.

Device status (offline) is not implemented in this layer yet:

- Last Will received (`online: false`), or **two missed status heartbeats** — with status published every **5 minutes**, that equals **10 minutes** without status.

## Folders

| Folder | Contents |
|---|---|
| `Entities/` | `WeightReading` |
| `ValueObjects/` | Planned: `DeviceId`, `Weight`, `RequestId` |
| `Services/` | `MealDetector`, `DetectionThresholds` |
| `Events/` | `FeedingEvent` (`Meal`, `Refill`) |
