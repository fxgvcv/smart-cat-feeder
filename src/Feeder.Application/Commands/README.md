# Commands/

Comandos da aplicação. Previstos:

- `RequestTare` — gera `requestId`, publica via `ITareCommandPublisher`, aguarda resultado (timeout 10 s, sem reenvio automático)

Fluxo: MCP → HTTP → Function de comandos → `RequestTare` → MQTT `cmd/tare`.

Sem classes ainda.
