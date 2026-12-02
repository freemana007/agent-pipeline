# Reviewing agent-written changes

Agents in this repository implement a spec and open a pull request. A person decides whether it merges. CI can prove that format, the build, the tests, and the Pact file agree. It cannot prove that the spec was actually met, or that the agent did not wander.

Use the pull request template as the agenda. If a box is ticked and the diff does not support it, that is the review.

## Read in this order

1. The spec (an issue, or a file in `docs/tasks/`). Note the acceptance criteria and the out-of-scope list.
2. The test diff. Each criterion should show up as a new or updated test. A missing test is a request for changes even when the production code looks right.
3. The production diff, against those tests. Confirm the code does what the test claims, not just what the test asserts by accident.
4. `pacts/TaskList.Client-TaskList.Api.json` if it changed. The contract is consumer-driven: the client project states what it needs, and the API has to meet that. A provider-only edit of the pact file is a smell.
5. `src/TaskList.Infrastructure/Migrations/` and `infra/sql/001_initial.sql` together, if the model changed. They are two views of one schema. SQLite gets the migration. Azure SQL gets the script.

## What to look for

**Tests that got quieter.** A deleted `[Fact]`, a removed `Assert`, a broader `Assert.Contains`, or a new `[Fact(Skip = ...)]` needs a reason in the pull request. "It failed" is not a reason. The whitespace test `Create_trims_surrounding_whitespace_in_titles` (formerly `Create_preserves_surrounding_whitespace_in_titles`, changed by task 003) locks in title trimming. It should not disappear.

**Scope.** The spec names out-of-scope work so the review can see it. Extra endpoints, a new package, a renamed public type, or a refactor of unrelated files goes back unless the spec asked for it.

**The contract.** Safe additions are usually a new optional JSON field, as long as existing pact interactions still verify. Renaming a field, changing `status` from a string, or changing a status code breaks `TaskList.Client` and must come with a regenerated pact. If the client did not change and the pact did, ask why.

**Errors.** Validation stays `400` problem details from `TaskValidation`. Missing tasks stay `404` with `{ "error": "Task not found." }`. A new error shape needs a reason.

**Data.** Migrations are generated with `dotnet ef` against SQLite. Reject a pull request that points `ApplyMigrationsOnStartup` at SQL Server, or that deletes `DatabaseConfiguration.EnsureMigrationsAreSafe`. The Azure SQL script must create the same columns the EF model expects.

**Secrets.** Diffs do not contain passwords, `.db` files, or a filled-in `sqlAdminPassword`. The CD workflow reads those from GitHub secrets.

**CI.** The workflow in `.github/workflows/ci.yml` is part of the factory. A change that disables format, the pending-model check, tests, or `git diff --exit-code -- pacts` does not merge.

## How to try it

```bash
dotnet test TaskList.sln
dotnet run --project src/TaskList.Api
```

Then exercise the acceptance criteria with curl or the Swagger UI at http://localhost:47231/swagger. For a contract change, the provider test log should list every interaction as verified. A green `dotnet test` already runs that verification.

## Merging

Merge only when CI is green and the checklist in the pull request is true. Squash or merge is a team choice. Do not merge a red build because the failure "looks unrelated". That failure is the next spec, or a fix on this branch.
