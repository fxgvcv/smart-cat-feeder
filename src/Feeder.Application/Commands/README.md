# Commands/

Application commands. Planned:

- `RequestTare` — generate `request_id`, publish via `ITareCommandPublisher`, wait for result (10 s timeout, no automatic retry)

Flow: MCP → HTTP → Commands Function → `RequestTare` → MQTT `cmd/tare`.

No classes yet.
