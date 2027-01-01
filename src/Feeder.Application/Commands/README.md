# Commands/

Application commands. Planned:

- `RequestTare` — generate `request_id`, persist Pending, publish via `ITareCommandPublisher`. If publish throws, mark Failed with `PUBLISH_FAILED` and rethrow. Does not wait: the result returns through ingestion. Wait for that result is configurable (default 15 s) at the caller that polls `GetTareRequest`.
- `TareScale` — used by MCP `tare_scale`. Checks `GetDevicePresence`, calls `ICommandsTareClient`, then polls `GetTareRequest` every 500 ms with `TimeProvider`. Offline or unknown devices return `not_sent` and do not send. Wait default 15 s (`Tare:WaitSeconds`).

Flow: MCP → HTTP → Commands Function → `RequestTare` → MQTT `cmd/tare`. The result returns through ingestion.
