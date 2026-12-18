# simulator/

ESP32 simulator in .NET.

## Responsibility

Publish MQTT messages identical to the firmware, following the contract in `contracts/`, for development without hardware.

## What belongs here

- C# project that emulates telemetry, status (every 5 min), and `cmd/tare` responses
- Configuration for local Mosquitto or Event Grid

Nothing implemented yet.
