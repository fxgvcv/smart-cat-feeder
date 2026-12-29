# Feeder.Functions.Commands

Commands Azure Function (.NET isolated).

## Responsibility

- Trigger: HTTP `POST /api/devices/{deviceId}/tare` (`AuthorizationLevel.Function`)
- Validate `feeder-NN`, call Application `RequestTare`, return 202 Accepted with `request_id`
- The Function only publishes `cmd/tare` (MQTT client id `feeder-commands`). The result returns through ingestion.

Local settings: copy [`local.settings.example.json`](local.settings.example.json) to `local.settings.json` (gitignored). No authentication in the local environment.
