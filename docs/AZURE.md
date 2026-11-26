# Azure setup

The API is ready to run on Azure Container Apps with Azure SQL and Application Insights. The Bicep and the CD workflow are a sketch: they are real templates, and they do not deploy from this demo until you opt in. Local `dotnet test` does not need an Azure subscription.

## What gets created

`infra/main.bicep` deploys, into one resource group:

| Resource | Name shape | Role |
| --- | --- | --- |
| Log Analytics workspace | `{prefix}-logs` | Container Apps logs |
| Application Insights | `{prefix}-ai` | Traces and logs from the API when the connection string is set |
| Azure SQL server and a Basic database `tasklist` | `{prefix}-sql-{unique}` | Production database |
| Container Registry | alphanumeric `{prefix}{unique}` | Holds the API image |
| User-assigned managed identity | `{prefix}-id` | Pulls from the registry (`AcrPull`) |
| Container Apps environment and app | `{prefix}-env`, `{prefix}-api` | Runs the image on port 8080 |

The container app is configured with:

- `ASPNETCORE_ENVIRONMENT=Production`
- `Database__Provider=SqlServer`
- `Database__ApplyMigrationsOnStartup=false`
- `Database__ConnectionString` from a Container App secret
- `APPLICATIONINSIGHTS_CONNECTION_STRING` from a Container App secret

`sqlAdminPassword` is a secure parameter. `infra/main.example.bicepparam` contains the literal `replace-before-deploy` so the shape is visible. Do not put a real password in that file. CD passes `secrets.SQL_ADMIN_PASSWORD`.

The SQL firewall allows Azure services (`0.0.0.0`). Container Apps egress IPs are not always included in that rule. If the app cannot open SQL, add the environment's outbound IPs, or move the app into a VNet with a private endpoint. The demo template uses the simple rule and documents the gap.

Health probes call `/health/live` and `/health/ready`. Leave `enableHealthProbes` false for the first deployment if the image is still the public placeholder. The placeholder does not serve those paths.

## Why Azure SQL does not use the EF migration

`dotnet ef migrations add` runs against SQLite. The migration stores dates and strings as `TEXT`. EF Core will not apply that migration history to SQL Server, and `DatabaseConfiguration.EnsureMigrationsAreSafe` throws if startup migrations are enabled for `SqlServer`.

Local, CI, and the default Docker image use SQLite and `ApplyMigrationsOnStartup=true`. Azure uses `infra/sql/001_initial.sql`, which creates `dbo.Tasks` with `NVARCHAR` and `DATETIMEOFFSET`. When you change the EF model you add a SQLite migration **and** you update that script. A unit test checks that the script still creates `Tasks` with `Title`, `Status`, and `CreatedAt`.

For a longer-lived system, generate a SQL Server migration bundle and run that instead of the hand-written script:

```bash
dotnet ef migrations bundle \
  --project src/TaskList.Infrastructure \
  --startup-project src/TaskList.Api \
  --configuration Release
```

Do that only after the migrations have been generated with the SQL Server provider. Mixing the two histories in one `__EFMigrationsHistory` table will not work. Until then, the script is the bootstrap, and the app expects the table to exist before it serves traffic.

## GitHub configuration

Create a resource group and an Entra app registration for GitHub Actions. The CD job uses OIDC, so there is no client secret in GitHub.

1. Create the resource group in the subscription you want to deploy to. The workflow also creates it if `AZURE_RESOURCE_GROUP` and `AZURE_LOCATION` are set. Creating it first makes the role assignment easier.
2. In Entra ID, register an application. Add a federated credential for GitHub Actions: subject `repo:<org>/<repo>:ref:refs/heads/main`, issuer `https://token.actions.githubusercontent.com`. Add another if you use GitHub environments, with subject `repo:<org>/<repo>:environment:production`.
3. Grant that application's service principal **Contributor** on the resource group, and **User Access Administrator** if the Bicep role assignment (`AcrPull`) cannot be written by Contributor alone. Also grant **AcrPush** on the registry after the first deploy, or grant permission to create role assignments so the workflow identity can push images. The container app's own identity is granted `AcrPull` by Bicep. The GitHub identity is the one that pushes.
4. Set repository **variables** (not secrets):

   | Variable | Example |
   | --- | --- |
   | `AZURE_DEPLOY_ENABLED` | `true` to arm the workflow. Leave unset until the rest is ready |
   | `AZURE_RESOURCE_GROUP` | `rg-tasklist-demo` |
   | `AZURE_LOCATION` | `eastus` |
   | `AZURE_NAME_PREFIX` | `tasklist` |

5. Set repository **secrets**:

   | Secret | Purpose |
   | --- | --- |
   | `AZURE_CLIENT_ID` | Application (client) id of the federated app |
   | `AZURE_TENANT_ID` | Entra tenant id |
   | `AZURE_SUBSCRIPTION_ID` | Target subscription |
   | `SQL_ADMIN_PASSWORD` | Azure SQL admin password. Not stored in git |
   | `PACT_BROKER_BASE_URL` | Broker or PactFlow base URL |
   | `PACT_BROKER_TOKEN` | Broker token used by `can-i-deploy` |

6. Create a GitHub Environment named `production` if you want a manual approval in front of the job. The workflow sets `environment: production`.

`AZURE_DEPLOY_ENABLED` must be the string `true`. Anything else, including an empty variable, skips the job so `main` stays green while the sketch is unused.

## What the workflow does once armed

`.github/workflows/cd.yml` runs on push to `main` and on `workflow_dispatch`:

1. `can-i-deploy` for pacticipant `TaskList.Api` at `github.sha`, environment `production`. No broker URL means the job fails closed.
2. `azure/login` with the OIDC secrets.
3. Bicep deploy with the public ASP.NET sample image and probes disabled, so the registry and SQL exist.
4. `docker build` and `docker push` to the registry output by the deployment.
5. Bicep deploy again with the real image and probes enabled.
6. A reminder step to apply `infra/sql/001_initial.sql` to the SQL host the deployment outputs. Wire `sqlcmd` or a migration bundle there before you send traffic. The step prints the server name. It does not embed a password in the workflow file.

Outputs you will use from `az deployment group show --name tasklist-infra`:

- `acrLoginServer`
- `containerAppFqdn`
- `sqlServerFqdn`
- `sqlDatabaseName`

The app is healthy when `https://<containerAppFqdn>/health/ready` returns `"status": "Healthy"`. That will fail until the SQL script has been applied, because the ready check opens the database.

## Local container

The Dockerfile does not need Azure. It overrides production settings back to SQLite under `/tmp` so the process can boot:

```bash
docker build -t tasklist-api .
docker run --rm -p 8080:8080 tasklist-api
curl http://127.0.0.1:8080/health
```

Container Apps settings replace those environment variables with the SQL Server values.
