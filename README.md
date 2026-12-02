# Task List software factory

A small .NET 8 task-list API, and a worked example of the pipeline around it: a written spec, agent instructions, quality gates, human review, and a sketched deploy to Azure. The product is deliberately small so the factory is the thing you can read in one sitting.

SQLite is the local database. Azure SQL is the production target. Nothing here stores a real secret.

## Run it

Requires the .NET 8 SDK.

```bash
dotnet restore TaskList.sln
dotnet tool restore
dotnet run --project src/TaskList.Api
```

Development listens on [http://localhost:47231](http://localhost:47231). Swagger UI is at [http://localhost:47231/swagger](http://localhost:47231/swagger). The first run creates `src/TaskList.Api/tasklist.dev.db` and applies the EF Core migration. That file is gitignored.

Useful checks:

```bash
curl http://localhost:47231/health
curl http://localhost:47231/tasks
curl -X POST http://localhost:47231/tasks \
  -H 'content-type: application/json' \
  -d '{"title":"Write the factory guide","notes":"Keep it shorter than the code."}'
```

A container built from the Dockerfile listens on port 8080 and uses a SQLite file under `/tmp`, so `docker run` works without Azure. Production configuration on Container Apps switches the same binary to Azure SQL. See [docs/AZURE.md](docs/AZURE.md).

## The factory

An agent does not start from a blank prompt. Work enters as a spec, the agent implements it on a branch, CI refuses the branch when format, build, tests, or the Pact contract fail, a person reviews the diff, and only then does main deploy.

```text
idea -> spec -> branch -> CI (format, build, test, Pact) -> review -> merge
     -> can-i-deploy -> Azure Container Apps + Azure SQL -> digest
```

Read [docs/FACTORY.md](docs/FACTORY.md) for the full loop, including triage, the daily digest, and failing-build alerts. [AGENTS.md](AGENTS.md) is the rule sheet an agent must follow. [CONTRIBUTING.md](CONTRIBUTING.md) is how to review the code an agent writes.

Status filtering is implemented. Two specs are still open, in the same shape as the GitHub issue forms under `.github/ISSUE_TEMPLATE/`:

| Spec | Kind | What it adds |
| --- | --- | --- |
| [docs/tasks/001-filter-tasks-by-status.md](docs/tasks/001-filter-tasks-by-status.md) | Feature | Done. `GET /tasks?status=` |
| [docs/tasks/002-task-due-dates.md](docs/tasks/002-task-due-dates.md) | Feature | Done. Optional `dueOn`, plus `GET /tasks?overdue=true` |
| [docs/tasks/003-trim-task-titles.md](docs/tasks/003-trim-task-titles.md) | Bug | Done. Titles are trimmed on create and update |

## Quality gates

CI (`.github/workflows/ci.yml`) runs these on every pull request and on every push to `main`:

```bash
dotnet restore TaskList.sln
dotnet tool restore
dotnet format TaskList.sln --verify-no-changes
dotnet build TaskList.sln -c Release
dotnet ef migrations has-pending-model-changes \
  --project src/TaskList.Infrastructure \
  --startup-project src/TaskList.Api
dotnet test TaskList.sln -c Release
git diff --exit-code -- pacts
```

`dotnet test` includes unit tests, WebApplicationFactory integration tests, the PactNet consumer tests, and the provider verification. Warnings are errors. Nullable is on.

The consumer tests rewrite `pacts/TaskList.Client-TaskList.Api.json`. The last CI step fails if that file is not committed. Details are in [docs/CONTRACTS.md](docs/CONTRACTS.md).

## HTTP API

| Method | Path | Behaviour |
| --- | --- | --- |
| GET | `/` | Service index |
| GET | `/health/live` | Process is up. Does not touch the database |
| GET | `/health/ready`, `/health` | Database check included |
| GET | `/tasks` | All tasks, oldest first. Optional `?status=todo`, `doing`, or `done`, and `?overdue=true` or `false`. Both together means both must match |
| POST | `/tasks` | Create. Returns 201 and a `Location` header |
| GET | `/tasks/{id}` | One task, or 404 |
| PATCH | `/tasks/{id}` | Update any of `title`, `notes`, `status`, `dueOn` |
| DELETE | `/tasks/{id}` | 204, or 404 |

A task looks like this:

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "title": "Buy milk",
  "notes": "",
  "status": "todo",
  "createdAt": "2026-01-01T00:00:01+00:00",
  "updatedAt": "2026-01-01T00:00:01+00:00",
  "dueOn": null
}
```

`status` is `todo`, `doing`, or `done`. Create requires a title that is 1 to 120 characters after leading and trailing whitespace is trimmed. Notes are optional and capped at 2000 characters. Omitted notes are stored as `""`. Status defaults to `todo`.

Titles are trimmed on create and update, so `"  Buy milk  "` is stored as `"Buy milk"`. Internal spaces are kept. Notes are stored exactly as sent. See [task 003](docs/tasks/003-trim-task-titles.md).

`dueOn` is an optional calendar date, `"YYYY-MM-DD"`, or `null`. On create, omitting it means `null`. On `PATCH`, a date sets it, `null` clears it, and leaving the property out keeps the current value. Anything that is not a real calendar date in that form is a `400` naming `dueOn`.

A task is overdue when its `dueOn` is before today's UTC date and its status is not `done`. Tasks without a `dueOn` are never overdue. `?overdue=` accepts only `true` or `false`; anything else is a `400`. See [task 002](docs/tasks/002-task-due-dates.md).

Validation failures are `400` problem details. An unknown id is `404` with `{ "error": "Task not found." }`. A non-guid id is also `404`.

`POST /provider-states` exists only when `ContractTests:ExposeProviderStates` is `true`. Production does not set that flag. It is how Pact puts the database into a known state. It is not part of the product API.

## Layout

```text
src/TaskList.Domain            Task item, status, validation rules
src/TaskList.Infrastructure   EF Core DbContext, SQLite migration, SQL Server wiring
src/TaskList.Api              Minimal API, health, Swagger, structured logs
src/TaskList.Client           Typed HttpClient. The example Pact consumer
tests/TaskList.UnitTests
tests/TaskList.IntegrationTests
tests/TaskList.ConsumerTests  Writes pacts/TaskList.Client-TaskList.Api.json
tests/TaskList.ProviderTests  Replays that pact against Kestrel
pacts/                        Committed contract
infra/                        Bicep for Container Apps, Azure SQL, Application Insights
docs/                         Factory, Azure, and contract guides, plus example specs
.github/                      CI, CD sketch, issue forms, pull request template
```

## Configuration

`Database:Provider` is `Sqlite` or `SqlServer`. `Database:ConnectionString` comes from configuration or the environment (`Database__ConnectionString`). Local and CI use SQLite and apply migrations on startup. Production sets `Database__Provider=SqlServer` and `Database__ApplyMigrationsOnStartup=false`.

The checked-in EF migration targets SQLite. It cannot be applied to Azure SQL. The startup path refuses that combination. Azure SQL is bootstrapped with `infra/sql/001_initial.sql`. See [docs/AZURE.md](docs/AZURE.md).

When `APPLICATIONINSIGHTS_CONNECTION_STRING` is set, traces and logs go to Application Insights through OpenTelemetry. Local runs leave it unset.

Production logs are single-line JSON. Development logs are plain console text. Swagger is on in Development, and whenever `Swagger:Enabled` is true.

## What is deliberately out of the product

Authentication, persistence beyond one database, pagination, and a user interface. Those are not required to show the factory. The three specs above are the next product changes.
