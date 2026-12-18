# Contrato MQTT (versão 1)

Fonte da verdade das mensagens entre o dispositivo (ESP32 ou simulador) e a nuvem. Schemas em `schemas/`, exemplos em `examples/`, descrição AsyncAPI em `asyncapi.yaml`.

## Convenções

| Convenção | Regra |
|---|---|
| Formato | JSON em UTF-8, um objeto por mensagem, no máximo 512 bytes |
| Nomes de campos | `snake_case`, **exceto** `requestId` (camelCase) em `cmd/tare` e `cmd/tare/result` |
| Consumo | quem consome ignora campos desconhecidos |
| Tempo | `ts` = epoch em milissegundos, UTC |
| Unidades | massa em gramas (`_g`), duração em segundos (`_s`), sinal Wi-Fi em dBm |
| Identificador | `deviceId` = client ID MQTT = nome no certificado; formato `feeder-NN` (ex.: `feeder-01`) |
| Versão | sem campo `v` = versão 1 |

## Transporte

- **Azure:** Event Grid MQTT broker, MQTT 3.1.1, porta 8883 com TLS 1.2+, certificado X.509 por dispositivo.
- **Local:** Mosquitto na porta 1883, sem TLS.
- Clean session = true. Keep-alive de 15 s.
- **Last Will:** tópico `status`, payload `{"online": false}`, QoS 1, retido.
- Cada dispositivo só publica em `feeder/{seu id}/telemetry`, `status` e `cmd/tare/result`, e só assina `feeder/{seu id}/cmd/#`.

## Tópicos

| Tópico | Direção | QoS | Retido | Quando |
|---|---|---|---|---|
| `feeder/{deviceId}/telemetry` | ESP32 → nuvem | 0 | não | quando o peso muda 3 g ou mais desde o último envio, ou a cada 5 min como heartbeat |
| `feeder/{deviceId}/status` | ESP32 → nuvem | 0 (Last Will: 1) | sim | no boot, a cada **5 min** e no Last Will |
| `feeder/{deviceId}/cmd/tare` | nuvem → ESP32 | 1 | não | sob demanda |
| `feeder/{deviceId}/cmd/tare/result` | ESP32 → nuvem | 0 | não | depois de cada `cmd/tare` |

**Offline na nuvem:** Last Will recebido, ou **dois** heartbeats de `status` perdidos (**10 min**, com publicação a cada 5 min).

## Mensagens

### `telemetry`

| Campo | Tipo | Obrigatório | Descrição |
|---|---|---|---|
| `ts` | inteiro | sim | ms (epoch, UTC), momento da leitura |
| `weight_g` | número | sim | peso após a tara, uma casa decimal; entre −500 e 6000 |
| `stable` | booleano | sim | `true` quando difere menos de 2 g da leitura anterior |
| `seq` | inteiro | sim | contador que reinicia em 0 a cada boot |

Schema: [`schemas/telemetry.schema.json`](schemas/telemetry.schema.json) · Exemplo: [`examples/telemetry.json`](examples/telemetry.json)

### `status`

| Campo | Tipo | Obrigatório | Descrição |
|---|---|---|---|
| `online` | booleano | sim | `false` só no Last Will |
| `ts` | inteiro | sim, exceto no Last Will | ms (epoch, UTC) |
| `fw` | string | sim, exceto no Last Will | versão do firmware em semver |
| `uptime_s` | inteiro | sim, exceto no Last Will | segundos desde o boot |
| `rssi` | inteiro | sim, exceto no Last Will | sinal do Wi-Fi em dBm |
| `cal_factor` | número | sim, exceto no Last Will | fator de calibração do HX711 |
| `last_tare_ts` | inteiro | sim, exceto no Last Will | última zeragem; 0 = nunca |
| `time_synced` | booleano | sim, exceto no Last Will | relógio já sincronizado por NTP |

O schema aceita a forma completa (`online: true` + campos) e o Last Will (só `online: false`).

Schemas/exemplos: [`schemas/status.schema.json`](schemas/status.schema.json) · [`examples/status.json`](examples/status.json) · [`examples/status-lastwill.json`](examples/status-lastwill.json)

### `cmd/tare` e `cmd/tare/result`

| Campo | Mensagem | Tipo | Obrigatório | Descrição |
|---|---|---|---|---|
| `requestId` | comando e resultado | string, até 36 caracteres | sim | gerado pela nuvem; o ESP32 só ecoa (camelCase) |
| `ok` | resultado | booleano | sim | `true` se a tara foi feita e gravada |
| `ts` | resultado | inteiro | sim | ms (epoch, UTC) |
| `error` | resultado | string | quando `ok` = false | `HX711_NOT_READY` ou `INVALID_COMMAND` |

Se o resultado não chegar em **10 s**, o backend reporta falha e não reenvia sozinho.

Schemas/exemplos: [`schemas/cmd-tare.schema.json`](schemas/cmd-tare.schema.json) · [`schemas/cmd-tare-result.schema.json`](schemas/cmd-tare-result.schema.json) · pasta [`examples/`](examples/)

## Tempo, ordem e duplicatas

- A ingestão guarda `ts` (medição) e `received_at` (chegada). Histórico e refeições usam `ts`.
- Se `received_at − ts` passar de 60 s, ou `ts` estiver no futuro, a leitura recebe a marca `clock_skew` e fica fora da detecção de refeições.
- Um salto em `seq` indica leituras perdidas; `seq` voltando a 0 indica reboot.
- A chave única de uma leitura é `(deviceId, ts)`; repetidas são descartadas.

## Versionamento

- Acrescentar campo opcional ou tópico novo mantém a versão 1.
- Remover, renomear, mudar tipo ou unidade, ou tornar um campo obrigatório cria a versão 2, que traz `"v": 2` no payload.
