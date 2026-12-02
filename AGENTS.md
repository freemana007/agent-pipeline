# Agent guide

This file is the contract for an agent changing the task-list service. Read the spec you were given, then follow this. If the spec and this file disagree about safety, this file wins. If they disagree about product behaviour, the spec wins and you say so in the pull request.

## What this repository is

A .NET 8 minimal API for a task list, plus the factory around it: specs, tests, Pact contracts, CI, and a sketched Azure deploy. The product code is small on purpose. Do not turn it into a platform.

Projects:

- `src/TaskList.Domain` holds the task model and validation. No ASP.NET, no EF.
- `src/TaskList.Infrastructure` holds EF Core. SQLite is the migration provider. SQL Server is selected only by configuration.
- `src/TaskList.Api` is the HTTP host.
- `src/TaskList.Client` is a separate typed `HttpClient`. It must not reference the API project. That split is what makes the Pact consumer honest.
- Tests live under `tests/`. The committed pact is `pacts/TaskList.Client-TaskList.Api.json`.

## Commands

From the repository root, with the .NET 8 SDK:

```bash
dotnet restore TaskList.sln
dotnet tool restore
dotnet format TaskList.sln
dotnet build TaskList.sln
dotnet test TaskList.sln
dotnet run --project src/TaskList.Api
```

`dotnet run` serves Development at http://localhost:47231 and opens Swagger at `/swagger`.

Before you finish, these must pass. CI runs the same checks:

```bash
dotnet format TaskList.sln --verify-no-changes
dotnet build TaskList.sln -c Release
dotnet ef migrations has-pending-model-changes \
  --project src/TaskList.Infrastructure \
  --startup-project src/TaskList.Api
dotnet test TaskList.sln -c Release
git diff --exit-code -- pacts
```

`dotnet test` runs unit tests, integration tests (`WebApplicationFactory`), consumer Pact tests, and provider verification. Provider verification starts the API on a real port. Do not replace it with the in-memory test server. Pact's native verifier cannot call that server.

## Conventions

- C# with nullable enabled, file-scoped namespaces, and the warnings in `Directory.Build.props` treated as errors. Do not lower `AnalysisLevel` or turn warnings off to get a green build.
- Style is whatever `dotnet format` produces from `.editorconfig`. Run format instead of hand-tuning whitespace.
- Keep HTTP handlers thin. Validation rules belong in `TaskList.Domain.TaskValidation`. Persistence belongs in EF. The client DTO is allowed to duplicate the JSON shape. Do not share a DTO project between the API and the client.
- Structured logs use `LoggerMessage` (the source generator). Message templates use names, not string interpolation.
- New behaviour needs a test at the layer that can see it. HTTP status codes and JSON bodies belong in `tests/TaskList.IntegrationTests`. Pure rules belong in `tests/TaskList.UnitTests`.
- JSON enums are camel-case strings: `todo`, `doing`, `done`.
- List order is oldest `createdAt`, then `id`. The ordering happens in memory because SQLite cannot translate `DateTimeOffset` in `ORDER BY`. Do not push that `OrderBy` back into the EF query unless you also change the column type and prove it on SQLite.

## Definition of done

- Every acceptance criterion in the spec has a test that fails if the behaviour is reverted.
- `dotnet format --verify-no-changes`, `dotnet build`, and `dotnet test` pass.
- If you changed the EF model: add a migration with `dotnet ef migrations add <Name> --project src/TaskList.Infrastructure --startup-project src/TaskList.Api`, and update `infra/sql/001_initial.sql` so Azure SQL matches. `migrations has-pending-model-changes` must exit 0.
- If you changed the JSON shape or a call the client makes: update `src/TaskList.Client`, regenerate the pact by running the consumer tests, commit `pacts/TaskList.Client-TaskList.Api.json`, and leave the provider test green.
- Docs (`README.md`, this file, `docs/`) match the code when a command, endpoint, or setting changed.
- The pull request description uses `.github/PULL_REQUEST_TEMPLATE.md` and maps each criterion to a test.

## You must not

- Delete a test, skip a test, or weaken an assertion to make CI pass. If a spec changes behaviour that a test locks in, update that test to the new behaviour and say why. `Create_trims_surrounding_whitespace_in_titles` locks in title trimming. Task 003 changed it from the old untrimmed-title lock. Change it only if a spec changes that behaviour.
- Change the public JSON contract without updating the consumer pact in the same change. The provider test reads the committed pact. A green provider test against a stale pact is not a pass.
- Edit `.github/workflows/ci.yml` to skip format, the migration check, tests, or the pact diff.
- Commit secrets, `.db` files, connection strings that contain a password, or a real value for `sqlAdminPassword`.
- Set `Database:ApplyMigrationsOnStartup` to true for `SqlServer`. The SQLite migration cannot be applied to Azure SQL. `DatabaseConfiguration.EnsureMigrationsAreSafe` throws if you try. Do not remove that guard.
- Expose `POST /provider-states` outside the provider test host. `ContractTests:ExposeProviderStates` stays false in appsettings.
- Expand the spec. Filtering, due dates, and title trimming are separate tasks. Do not implement a second one because it was nearby.
- Add authentication, a new database provider, or a UI unless the spec asks for it.
- Refactor unrelated code. A drive-by rename makes the review about the rename.

## Picking up a spec

The ready specs are in `docs/tasks/`. Use the same headings when you write a new one: goal, acceptance criteria, out of scope, contract impact.

Work on a branch. Point the pull request at the spec. CI must be green before a person reviews. Review criteria are in `CONTRIBUTING.md`.
