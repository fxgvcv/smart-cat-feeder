# Commands/

Application commands. Planned:

- `RequestTare` — generate `request_id`, persist Pending, publish via `ITareCommandPublisher`. If publish throws, mark Failed with `PUBLISH_FAILED` and rethrow. Does not wait: the result returns through ingestion. Wait for that result is configurable (default 15 s) at the caller that polls `GetTareRequest`.

Flow: MCP → HTTP → Commands Function → `RequestTare` → MQTT `cmd/tare`.
