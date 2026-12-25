# .github/workflows/

GitHub Actions for the Smart Cat Feeder monorepo.

## Cloud CI

[`cloud-ci.yml`](cloud-ci.yml) runs on pull requests and pushes that touch cloud paths (`src/`, `tests/`, `tools/`, `infra/`, and shared build files), targeting `trunk/cloud` and `main`.

Jobs:

- **Build and test** — restore, build, and `dotnet test` with per-project coverage XML. Infrastructure integration tests start a SQL Server container; Docker is available on `ubuntu-latest`.
- **SonarQube Cloud** — SonarScanner for .NET with coverage import and quality-gate wait. The same `dotnet test` coverage run includes Infrastructure integration tests.
- **Snyk Open Source** — `snyk test` on the solution NuGet graph, high severity and above. A following report-only step repeats the scan with `--severity-threshold=low`, never fails the job, and writes findings to the job summary.
- **Snyk IaC** — compile `infra/` Bicep to ARM JSON, then `snyk iac test` with `--policy-path=.snyk`, high severity and above. A following report-only step repeats the scan with `--severity-threshold=low`, never fails the job, and writes findings to the job summary. The repo-root `.snyk` file ignores accepted IaC findings; CI passes `--policy-path` because the scan target is `tmp/snyk-arm`.

Required configuration (never commit values):

| Name | Kind | Used by |
|---|---|---|
| `SONAR_TOKEN` | secret | SonarQube Cloud |
| `SONAR_ORGANIZATION` | repository variable | SonarQube Cloud |
| `SONAR_PROJECT_KEY` | repository variable | SonarQube Cloud |
| `SNYK_TOKEN` | secret | Snyk Open Source and Snyk IaC |

The SonarQube Cloud project's main branch is `trunk/cloud`.

Firmware CI, deploy, AsyncAPI validation, branch protection, and `snyk monitor` are out of scope for this workflow.
