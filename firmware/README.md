# firmware/

Firmware do ESP32 em C++ (Arduino).

## Responsabilidade

Ler o HX711, conectar Wi-Fi, sincronizar NTP, publicar telemetria e status MQTT e receber `cmd/tare`.

## O que entra aqui

- Sketch / PlatformIO do dispositivo
- Publicação nos tópicos definidos em `contracts/`
- Assinatura de `feeder/{deviceId}/cmd/#`
- Wi-Fi e certificados em `secrets.h` (fora do git; ver `.gitignore`)

Nada implementado ainda. Contrato: `contracts/README.md`.
