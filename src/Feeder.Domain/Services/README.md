# Services/

- `MealDetector` — detects meals and refills from ordered `WeightReading` values
- `DetectorSnapshot` — immutable detector state for save and restore (`ToSnapshot` / `FromSnapshot`)
- `DetectionThresholds` — named defaults used by the detector and tests

Planned later:

- `DeviceStatusEvaluator` — evaluates online/offline (Last Will or 2 missed status / 10 min)
