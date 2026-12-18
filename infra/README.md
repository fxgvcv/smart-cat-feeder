# infra/

Infraestrutura como código em Bicep.

## Responsabilidade

Provisionar os recursos Azure do projeto de forma repetível.

## Estrutura prevista

- `main.bicep` — orquestra os módulos
- `modules/` — um módulo por recurso (`eventgrid`, `eventhubs`, `function-app`, `sql`, `containerapps`, `monitoring`)
- `params/` — parâmetros por ambiente

O módulo `function-app.bicep` será usado duas vezes (ingestão e comandos).

Nada implementado ainda. Sem deploy nesta fase.
