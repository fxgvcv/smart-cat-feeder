# simulator/

ESP32 feeder simulator in .NET. Publishes MQTT telemetry and status identical to the firmware contract in `contracts/`, for local development without hardware.

## Time

Timestamps (`ts`) always come from the **real clock**, plus optional `--clock-offset-seconds`. The simulator never invents or freezes time.

Faster demos use `--speed N` (sample N times per wall-clock second; scenario durations ÷ N). That compresses wall waits only. For meal detection to close on an accelerated run, scale **business rules** in the Ingestion Function via `Detection__WindowSeconds` (for example `5` with `--speed 60`). Do **not** scale the 60 s clock-skew tolerance.

## Run

Against the local Event Grid from `tools/local-event-grid` (docker-compose on port 1883):

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario meal \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883
```

| Flag | Default | Meaning |
|---|---|---|
| `--scenario` | (required) | `idle`, `meal`, `nibbles`, `refill`, `day` |
| `--device` | `feeder-01` | MQTT client id and topic prefix |
| `--host` / `--port` | `127.0.0.1` / `1883` | Broker |
| `--speed` | `1` | Samples per wall second; durations ÷ speed |
| `--heartbeat-seconds` | `300` | Telemetry and status heartbeat |
| `--clock-offset-seconds` | `0` | Added to real UTC for `ts` (faulty-clock demos) |
| `--noise` | off | Optional ±0.3 g noise on stable samples |
| `--crash-after-seconds` | off | After S wall seconds, drop MQTT without DISCONNECT (Last Will) |
| `--freeze-after-seconds` | off | After S wall seconds, stop publishes but keep MQTT (no Last Will) |

Use only one of `--crash-after-seconds` or `--freeze-after-seconds`. Both apply to any scenario. When set, the session stays open past the scenario timeline until the mode fires (freeze then holds until Ctrl+C).

The simulator subscribes to `feeder/{id}/cmd/tare`. On a command it tares (current weight becomes ~0 g), sets `last_tare_ts`, includes that timestamp on later telemetry and status, and publishes `cmd/tare/result` with `ok` true, `ts`, and the same `request_id`.

Each publish is printed. At the end the simulator prints what the cloud should have recorded.

See [`docs/local-development.md`](../docs/local-development.md) for end-to-end meal, accelerated, faulty-clock, and device presence walks.

## Layout

| Project | Role |
|---|---|
| `Feeder.Simulator` | CLI, scenarios, device emulator, MQTTnet client |
| `Feeder.Simulator.Tests` | xUnit tests with `FakeTimeProvider` |

Firmware behavior (stability, publish delta, heartbeat, seq, payloads) is pure and testable with `TimeProvider`.
