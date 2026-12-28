# Messaging/

Event Grid MQTT client that implements `ITareCommandPublisher` (publishes `cmd/tare`).

`MqttTareCommandPublisher` uses MQTTnet. Client id `feeder-commands`. Topic `feeder/{deviceId}/cmd/tare`. QoS 1. Payload field `request_id`. Broker host and port come from configuration.
