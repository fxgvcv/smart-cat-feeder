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
2. The detector keeps the stable readings of the last 5 minutes, relative to the current reading's timestamp. The window includes the current reading. The device sends only when the weight changes, so weight is constant between readings. When the window is trimmed, the detector also keeps the most recent stable reading older than the window start: that is the weight in effect at the window start. For `StartedAt`, that reading's timestamp is treated as the window start. That window is the detector's reading history.
3. A meal opens when the current weight is at least 5 g below the highest stable weight in the window. `StartedAt` is that highest reading's timestamp; start weight is that weight. If several readings share the highest weight, `StartedAt` is the latest of them. If that highest reading is the one kept as the weight in effect, `StartedAt` is the window start.
4. While a meal is open, a stable reading at least 3 g below the lowest weight so far in the meal is a new drop. It updates the meal lowest weight and the last-drop time. Smaller differences are noise and change nothing.
5. A meal closes on the first stable reading at least 5 minutes after the last drop. `EndedAt` is that reading's timestamp. `ConsumedGrams` = start weight − lowest weight in the meal. Noise on the closing reading does not change `ConsumedGrams`.
6. A refill happens when the current weight is at least 5 g above the lowest stable weight in the window. `AddedGrams` is that difference. If a meal is open, it closes first with `EndedAt` = refill timestamp, then the refill is emitted.
7. After a meal closes or a refill happens, the window resets to just the current reading, so the same drop or increase is not detected twice.
8. A reading for another device, or with a timestamp older than the last processed one, is rejected with `ArgumentException`. Ordering is the caller's job.
9. When a reading's `LastTareAt` is newer than the last tare the detector has seen, the reading is a tare, not a meal or refill. If a meal is open, it closes first with the last stable weight before this reading (`EndedAt` is that last stable timestamp). The window then resets to this reading. The jump itself emits no meal and no refill. The snapshot keeps `LastTareAt`. Readings without `LastTareAt` behave as in rules 1–8.

**Accepted loss:** two nibbles more than 5 minutes apart are not combined. The earlier weight is still the weight in effect at the window start, but each 3 g drop is below the 5 g meal threshold, so no meal is emitted. That food is an accepted loss in v1. The same is true of slow 3 g drift with gaps longer than 5 minutes.

### Example: 10:00–10:09

Device `feeder-01`, defaults. Two 3 g nibbles 2 minutes apart become one 6 g meal because both still sit in the same 5-minute window with the 10:00 high weight. The meal then stays open until a reading 5 minutes after the last drop.

| Time | Reading | Window after the reading | State after | Events |
|---|---|---|---|---|
| 10:00 | 90.0 g stable | 90.0 | idle | none |
| 10:02 | 87.0 g stable | 90.0, 87.0 | 3 g below 90.0, below the 5 g meal threshold; idle | none |
| 10:04 | 84.0 g stable | 90.0, 87.0, 84.0 | 6 g below the highest weight 90.0 at 10:00; meal opens. Last drop 10:04, lowest 84.0 | none |
| 10:06 | 83.8 g stable | 90.0, 87.0, 84.0, 83.8 | 0.2 g below the meal lowest; noise, meal stays open | none |
| 10:08:59 | 84.0 g stable | 87.0 at window start 10:03:59 (the 10:02 reading, still in effect), 84.0, 83.8, 84.0 | 4 min 59 s after last drop; meal stays open | none |
| 10:09 | 84.0 g stable | reset to 84.0 | 5 min after last drop; meal closes | `Meal(StartedAt=10:00, EndedAt=10:09, ConsumedGrams=6.0)` |

The window slides with the reading timestamps. It is not aligned to clock buckets such as 10:00–10:05 and 10:05–10:10. A 300.0 g reading at 10:00, then 297.0 g at 10:04 and 294.0 g at 10:06, is still one 6 g meal: at 10:06 the 10:00 weight is the weight in effect at the window start 10:01.

## Presence rules

`DevicePresence.Evaluate` decides Online/Offline/Unknown at query time from the last stored `DeviceStatus`. Presence is not persisted.

Defaults:

| Threshold | Default | Meaning |
|---|---|---|
| Offline after | 600 s | Two missed 5-minute status heartbeats |

Rules:

1. No stored status → Unknown / NeverSeen.
2. Last Will (`IsLastWill`) → Offline / LastWill.
3. `now − LastSeenAt >= OfflineAfterSeconds` → Offline / Silent.
4. Otherwise → Online (no reason).

`LastSeenAt` is the Event Hubs enqueue time of the last accepted status message.

## Folders

| Folder | Contents |
|---|---|
| `Entities/` | `WeightReading`, `DeviceStatus` |
| `ValueObjects/` | Planned: `DeviceId`, `Weight`, `RequestId` |
| `Services/` | `MealDetector`, `DetectorSnapshot`, `DetectionThresholds`, `DevicePresence`, `PresenceThresholds` |
| `Events/` | `FeedingEvent` (`Meal`, `Refill`) |
