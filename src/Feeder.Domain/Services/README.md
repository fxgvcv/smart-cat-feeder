# Services/

- `MealDetector` — detects meals and refills from ordered `WeightReading` values; a newer `LastTareAt` closes an open meal with pre-tare data and resets the window without treating the jump as a meal or refill
- `DetectorSnapshot` — immutable detector state for save and restore (`ToSnapshot` / `FromSnapshot`)
- `DetectionThresholds` — named defaults used by the detector and tests
- `DevicePresence` — evaluates Online/Offline/Unknown at query time (Last Will or Silent after 10 min)
- `PresenceThresholds` — named defaults used by presence evaluation and tests
