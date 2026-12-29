# Local Event Grid

Developer-only MQTT broker that imitates Azure Event Grid MQTT routing. It is not referenced by production projects and is never deployed.

- MQTTnet server on port 1883, no TLS, no authentication
- A device client may publish only to its own `feeder/{client id}/telemetry`, `status`, and `cmd/tare/result`
- The service client `feeder-commands` may publish only to `feeder/+/cmd/tare`
- Accepted publishes on `feeder/+/telemetry`, `feeder/+/status`, and `feeder/+/cmd/tare/result` become CloudEvents and go to Event Hubs `feeder-telemetry` with partition key = MQTT topic
- Subscribers still receive publishes; retained messages and Last Will keep normal broker behavior

See [`docs/local-development.md`](../../docs/local-development.md).
