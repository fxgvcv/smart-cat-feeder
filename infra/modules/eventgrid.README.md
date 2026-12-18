# eventgrid module

Provisions the **Azure Event Grid Namespace MQTT broker** and wires MQTT traffic toward Event Hubs.

## Resources

| Resource | Type | Notes |
|---|---|---|
| Event Grid Namespace | `Microsoft.EventGrid/namespaces` | MQTT broker (`topicSpacesConfiguration.state = Enabled`), system-assigned MI |
| Topic space | `…/topicSpaces` | Templates for `feeder/{device_id}/…` contract topics |
| Permission bindings | `…/permissionBindings` | `$all` Publisher + Subscriber (tighten later) |
| Custom topic | `Microsoft.EventGrid/topics` | MQTT **route destination** |
| Event subscription | `Microsoft.EventGrid/eventSubscriptions` | Push CloudEvents → Event Hub |

## MQTT → Event Hubs routing (what Bicep can express)

Supported path in this module (single deployment):

1. MQTT clients publish to the Event Grid Namespace broker.
2. Namespace routing sends all MQTT messages to a **custom Event Grid topic** (`routeTopicResourceId`).
3. An event subscription on that topic **pushes** CloudEvents to the Event Hub.
4. The namespace MI is granted **Event Grid Data Sender** on the custom topic and **Azure Event Hubs Data Sender** on the Event Hubs namespace (for MI-based delivery / future namespace-topic migration).

### Limitation / preview notes

- **No direct “MQTT → Event Hub” property** exists on the namespace. Routing always targets an Event Grid topic (custom **or** namespace topic), then an event subscription forwards to Event Hubs.
- **Namespace-topic routing** (higher throughput, pull delivery) is Microsoft’s preferred production path, but setting `routeTopicResourceId` to a *child* namespace topic in the same template creates a create-order cycle in ARM/Bicep. That path needs a two-step deploy (create topic + subscription, then patch routing) or CLI after the first deploy. This module uses the **custom topic** path so one `az deployment group create` works.
- MQTT broker / topic spaces APIs still use **`2024-06-01-preview`** (and related preview docs). Expect occasional schema drift; pin and re-validate before production.
- **Device and Commands certificates are not created here** (no secrets in repo). After deploy, register a CA or clients on the namespace (`az eventgrid namespace ca-certificate` / clients) before MQTT connects.
- Disabling public network access on the namespace breaks MQTT routing — keep public access enabled unless you redesign networking.

## Contract topic templates

Default templates (override via `topicTemplates`):

- `feeder/+/telemetry`
- `feeder/+/status`
- `feeder/+/cmd/tare`
- `feeder/+/cmd/tare/result`

## Outputs

Hostname for clients: `{namespace}.eventgrid.azure.net:8883` (MQTT over TLS).
