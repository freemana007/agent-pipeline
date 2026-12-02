# The software factory

This repository is a small, runnable picture of an agent-driven pipeline. The product is a task-list API. The factory is everything that takes an idea from a sentence to a running revision on Azure, with a person still in the loop.

## The loop

```mermaid
flowchart TD
  idea[Idea or bug report]
  spec[Spec: goal, acceptance criteria, out of scope]
  branch[Agent implements on a branch]
  ci[CI: restore, format, build, tests, Pact]
  fix[Agent updates the branch]
  review[Human review against the checklist]
  merge[Merge to main]
  broker[Publish verification, then can-i-deploy]
  azure[CD: image, Bicep, Container Apps, Azure SQL]
  digest[Daily digest of what merged]

  idea --> spec --> branch --> ci
  ci -->|red| fix --> ci
  ci -->|green| review
  review -->|changes requested| fix
  review -->|approved| merge --> broker
  broker -->|not allowed| fix
  broker -->|allowed| azure --> digest
```

Each box has an owner and an artefact.

| Stage | Who | Artefact |
| --- | --- | --- |
| Idea | Anyone | A sentence in chat or a ticket |
| Spec | A person, sometimes with an agent's help | Issue form, or a file in `docs/tasks/` |
| Build | Claude, started by the `ready` label | A `claude/` branch, then a pull request a person opens from the agent's link |
| CI | GitHub Actions | `.github/workflows/ci.yml` |
| Review | A person | `CONTRIBUTING.md` and the PR template |
| Contract gate | Pact Broker or PactFlow | `can-i-deploy` in `.github/workflows/cd.yml` |
| Deploy | GitHub Actions, OIDC to Azure | `infra/main.bicep` |
| Digest | A scheduled job | A short summary of merged work |

The spec is the unit of work. It has a goal, acceptance criteria, and an out-of-scope list. The issue forms in `.github/ISSUE_TEMPLATE/` use those headings. The three files in `docs/tasks/` are examples an agent can pick up without waiting for GitHub.

`AGENTS.md` tells the agent how to build, what done means, and what it must not do. The important prohibitions are: do not delete or weaken tests to go green, and do not change the JSON contract without updating the consumer pact.

## Starting the agent

`.github/workflows/claude.yml` runs Claude Code in GitHub Actions. It starts in two ways:

1. **The `ready` label on an issue.** Adding `ready` is how a person says "I have read this spec and I accept it." Claude takes the issue as the spec, follows `AGENTS.md`, runs the same checks as CI, and pushes a `claude/issue-<number>-...` branch. It replies on the issue with a link that opens the pull request, plus a description written from the PR template. Opening the pull request from that link is the person's next step, and it starts CI.
2. **`@claude` in a comment** on an issue or pull request, for example `@claude CI is red on this pull request, fix it`. On an open pull request, Claude pushes to that pull request's branch.

Only people with write access can start it. The action ignores labels and mentions from anyone else, which matters because this repository is public. The issue text is still input from whoever wrote it, which is why `ready` is applied by a person who has read it. Claude cannot approve pull requests and is told never to merge them. Branch protection on `main` requires CI to pass either way. Its commits come from the Claude GitHub App, not from a person's account. One run per issue or pull request happens at a time.

The labels:

| Label | Meaning |
| --- | --- |
| `needs-spec` | The idea is not yet a spec an agent can build. Triage drafts one. |
| `ready` | A person accepted the spec. Adding it starts the agent. |
| `bug`, `feature` | Set by the issue forms. |

### One-time setup

1. Install the Claude GitHub App on this repository: https://github.com/apps/claude
2. On a machine with a Claude Pro or Max plan, run `claude setup-token`. Save the token as the repository secret `CLAUDE_CODE_OAUTH_TOKEN` (Settings → Secrets and variables → Actions). Agent runs count against that plan's usage.

Until both are done, adding `ready` starts a run that fails at the Claude step. Nothing else breaks.

## What CI actually checks

On every pull request, and on every push to `main`:

1. `dotnet restore`
2. `dotnet format --verify-no-changes`
3. `dotnet build` with warnings as errors
4. `dotnet ef migrations has-pending-model-changes`, so a model edit without a migration fails
5. `dotnet test`, which includes unit tests, integration tests, Pact consumer tests, and provider verification
6. `git diff --exit-code -- pacts`, so a contract change that was not committed fails

A red check sends the agent back to the branch. The agent does not edit the workflow to hide the check. Reviewers treat that edit as a reason to close the pull request.

## Contract gate before Azure

Unit and integration tests know the API from the inside. Pact checks a different question: does this API still do what `TaskList.Client` was written to expect?

Locally and in CI, that check is a file. The consumer tests write `pacts/TaskList.Client-TaskList.Api.json`. The provider tests start Kestrel and replay the file. See [CONTRACTS.md](CONTRACTS.md).

A broker is the same check across repositories and versions. The shape used before deploy is:

1. The consumer pipeline publishes the pact to a Pact Broker or PactFlow, tagged with the consumer version.
2. This API's pipeline verifies the pact and publishes the verification result, tagged with the provider version (`github.sha`).
3. The CD job runs `can-i-deploy` for `TaskList.Api` at that version into the `production` environment.
4. Only a successful `can-i-deploy` continues into `azure/login` and the Bicep deployment.

`.github/workflows/cd.yml` contains that step. It does not run until the repository variable `AZURE_DEPLOY_ENABLED` is `true`, and it refuses to continue when `PACT_BROKER_BASE_URL` is empty. This demo verifies from the committed file, so a broker is not required to run the tests. It is required before a real production deploy, because that is the moment a consumer in another repository can veto a breaking API.

## Deploy

After `can-i-deploy`, CD logs in to Azure with OIDC (no stored client secret), deploys `infra/main.bicep`, pushes the image to Azure Container Registry, and points the Container App at that image. The app runs with `Database__Provider=SqlServer` and does not apply EF migrations on startup. Schema for Azure SQL is `infra/sql/001_initial.sql`, applied as a step in front of traffic. The full secret list and the reason the SQLite migration stays off SQL Server are in [AZURE.md](AZURE.md).

```mermaid
flowchart LR
  merge[Merge to main]
  can[can-i-deploy]
  acr[Push image to ACR]
  bicep[Bicep: Container Apps, Azure SQL, App Insights]
  sql[Apply infra/sql/001_initial.sql]
  app[Container App revision]

  merge --> can --> acr --> bicep --> sql --> app
```

The workflow deploys a public placeholder image first, with health probes off, because the registry does not exist until Bicep creates it. The second deployment sets the real image and turns probes on. Probes call `/health/live` and `/health/ready`.

## Scheduled jobs

The pull-request loop is not the whole factory. Three jobs run on a clock. They do not change product code. They create the next spec, or they tell a person that the factory is stuck.

```mermaid
flowchart LR
  subgraph clocks [Scheduled jobs]
    triage[Triage]
    digest[Daily digest]
    alerts[Failing-build alerts]
  end

  inbox[New issues and failed runs]
  specs[Specs ready for an agent]
  people[People who need to look]

  inbox --> triage --> specs
  merge[Merged pull requests] --> digest --> people
  ci[Red main or red deploy] --> alerts --> people
```

**Triage.** On a weekday morning, list unlabeled issues and new bug reports. An agent can draft a spec in the issue-form shape (goal, acceptance criteria, out of scope, contract impact) and apply a `needs-spec` or `ready` label. A person accepts the spec before an implementation agent starts. Triage does not write production code.

**Daily digest.** After the deploy window, summarise what merged since the previous digest: pull request title, spec link, and whether the contract or the schema changed. Post it where the team already reads status. The digest is how a person who was not in the review still sees what the factory shipped. This demo does not wire a chat integration. The job's output is that summary.

**Failing-build alerts.** When CI on `main` fails, or when the CD job fails after `AZURE_DEPLOY_ENABLED` is on, notify the owning channel with the run URL and the first failing step. Do not auto-revert. The alert creates a bug spec if the failure is still red at the next triage. The agent that picks it up follows `AGENTS.md`, including the rule against weakening a test to go green.

## What a person still does

The factory does not remove review. A person writes or accepts the spec, reads the test diff, and merges. The checklist for that read is [CONTRIBUTING.md](../CONTRIBUTING.md). Scheduled jobs can draft and notify. They do not merge and they do not deploy around `can-i-deploy`.
