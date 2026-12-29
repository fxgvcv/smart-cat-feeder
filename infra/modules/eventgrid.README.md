# eventgrid module

Provisions the **Azure Event Grid Namespace MQTT broker** and wires MQTT traffic toward Event Hubs.

## Resources

| Resource | Type | Notes |
|---|---|---|
| Event Grid Namespace | `Microsoft.EventGrid/namespaces` | MQTT broker (`topicSpacesConfiguration.state = Enabled`), system-assigned MI |
| Topic spaces | `…/topicSpaces` | Device uplink/downlink use `${client.authenticationName}`; commands publish `feeder/+/cmd/tare` only |
| Client groups | `…/clientGroups` | `devices` (`attributes.role = "device"`) and `commands` (`attributes.role = "commands"`) |
| Permission bindings | `…/permissionBindings` | No `$all` Publisher/Subscriber on `feeder/+/…` |
| Custom topic | `Microsoft.EventGrid/topics` | MQTT **route destination** |
| Event subscription | `Microsoft.EventGrid/eventSubscriptions` | Push CloudEvents → Event Hub |

## MQTT authorization

Contract topics are `feeder/{device_id}/…`. Device clients must be registered with `authenticationName` equal to `device_id` (`feeder-NN`).

| Client group | Permission | Topic templates |
|---|---|---|
| `devices` | Publisher | `feeder/${client.authenticationName}/telemetry`, `…/status`, `…/cmd/tare/result` |
| `devices` | Subscriber | `feeder/${client.authenticationName}/cmd/#` |
| `commands` | Publisher | `feeder/+/cmd/tare` |

The commands client does not subscribe to `cmd/tare/result`. The result is routed to Event Hubs and handled by ingestion.

A device cannot publish `cmd/tare` for another feeder: device publish templates are bound to that client's authentication name, and only the `commands` group can publish `feeder/+/cmd/tare`.

Client groups are empty until MQTT clients exist. Registering those clients is a **pending step** (see below).

## MQTT → Event Hubs routing (what Bicep can express)

Supported path in this module (single deployment):

1. MQTT clients publish to the Event Grid Namespace broker.
2. Namespace routing sends MQTT messages to a **custom Event Grid topic** (`routeTopicResourceId`).
3. An event subscription on that topic **pushes** CloudEvents to the Event Hub.
4. The namespace MI is granted **Event Grid Data Sender** on the custom topic so routing can write to that topic.
5. The Event Hubs subscription sets a dynamic `PartitionKey` delivery attribute from the CloudEvent `subject` (the MQTT topic). Docs: [delivery properties](https://learn.microsoft.com/azure/event-grid/delivery-properties), [custom topic event subscriptions](https://learn.microsoft.com/azure/templates/microsoft.eventgrid/topics/eventsubscriptions).

### Least privilege: Event Hubs Data Sender

Delivery to Event Hubs **today** is the custom-topic event subscription. That path is handled by Event Grid's first-party delivery, **not** by the namespace managed identity. This module does **not** grant **Azure Event Hubs Data Sender** to the namespace identity.

Grant that role (and switch routing) only when migrating to a **namespace topic** with managed-identity push delivery.

### Limitation / preview notes

- **No direct “MQTT → Event Hub” property** exists on the namespace. Routing always targets an Event Grid topic (custom **or** namespace topic), then an event subscription forwards to Event Hubs.
- **Namespace-topic routing** (higher throughput, pull delivery) is Microsoft’s preferred production path, but setting `routeTopicResourceId` to a *child* namespace topic in the same template creates a create-order cycle in ARM/Bicep. That path needs a two-step deploy (create topic + subscription, then patch routing) or CLI after the first deploy. This module uses the **custom topic** path so one `az deployment group create` works.
- MQTT broker / topic spaces APIs still use **`2024-06-01-preview`**. Expect occasional schema drift; pin and re-validate before production.
- Disabling public network access on the namespace breaks MQTT routing — keep public access enabled unless you redesign networking.

## Pending: MQTT authentication (certificates)

The contract uses **X.509 per device** on MQTTS port 8883. This module does **not** register a CA certificate, device clients, or a Commands Function client, and it does **not** configure a certificate on the Commands Function App. Secrets and certificates stay out of the repo.

Until **Key Vault** (or an equivalent secret store) lands:

- Register a namespace CA (`az eventgrid namespace ca-certificate`) and clients after deploy.
- Device clients: `authenticationName` = `device_id`, `attributes.role` = `device`.
- Commands client: `attributes.role` = `commands`, plus a certificate the Function can load at runtime (not configured in Bicep today).

MQTT connections will fail until those clients exist and match the client-group queries.

## Outputs

Hostname for clients: `{namespace}.eventgrid.azure.net:8883` (MQTT over TLS).
