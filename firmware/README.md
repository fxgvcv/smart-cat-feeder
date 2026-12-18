# firmware/

ESP32 firmware in C++ (Arduino).

## Responsibility

Read the HX711, connect Wi-Fi, sync NTP, publish MQTT telemetry and status, and receive `cmd/tare`.

## What belongs here

- Device sketch / PlatformIO project
- Publishing to topics defined in `contracts/`
- Subscribing to `feeder/{device_id}/cmd/#`
- Wi-Fi and certificates in `secrets.h` (not in git; see `.gitignore`)

Nothing implemented yet. Contract: `contracts/README.md`.
