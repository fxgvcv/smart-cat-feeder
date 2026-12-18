# simulator/

Simulador do ESP32 em .NET.

## Responsabilidade

Publicar mensagens MQTT idênticas às do firmware, seguindo o contrato em `contracts/`, para desenvolvimento sem hardware.

## O que entra aqui

- Projeto C# que emula telemetria, status (a cada 5 min) e resposta a `cmd/tare`
- Configuração para Mosquitto local ou Event Grid

Nada implementado ainda.
