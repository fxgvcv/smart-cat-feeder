# infra/

Infrastructure as code in Bicep.

## Responsibility

Provision Azure resources for the project in a repeatable way.

## Planned layout

- `main.bicep` — orchestrates modules
- `modules/` — one module per resource (`eventgrid`, `eventhubs`, `function-app`, `sql`, `containerapps`, `monitoring`)
- `params/` — parameters per environment

The `function-app.bicep` module will be used twice (ingestion and commands).

Nothing implemented yet. No deploy in this phase.
