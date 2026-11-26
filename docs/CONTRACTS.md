# Consumer-driven contracts

`src/TaskList.Client` is a typed `HttpClient` for this API. It does not reference `TaskList.Api`. The Pact tests lock the JSON that client actually sends and reads. That is the contract. Integration tests can pass while the contract is wrong, because they live in the same solution and can drift together. Pact fails when the client's expectations and the running API disagree.

## Names

| Role | Pact name | Project |
| --- | --- | --- |
| Consumer | `TaskList.Client` | `src/TaskList.Client`, tests in `tests/TaskList.ConsumerTests` |
| Provider | `TaskList.Api` | `src/TaskList.Api`, verification in `tests/TaskList.ProviderTests` |

The file is `pacts/TaskList.Client-TaskList.Api.json`.

## What the client currently needs

The consumer tests cover the calls the client makes. They do not cover every route the API has. PATCH and DELETE are real, and they have integration tests. They are not in the pact until a consumer calls them. That is the point of a consumer-driven contract.

| Interaction | Provider state | Request | Response |
| --- | --- | --- | --- |
| List when empty | `no tasks exist` | `GET /tasks` | `200` and `[]` |
| Create | `no tasks exist` | `POST /tasks` with title and notes | `201` and a task whose status is `todo` |
| List when one exists | `a task exists` with `id`, `title`, `notes`, `status` | `GET /tasks` | `200` and that task |
| Get by id | `a task exists` | `GET /tasks/{id}` | `200` and that task |
| Missing task | `no tasks exist` | `GET /tasks/{id}` | `404`. The client returns null |

`id` and the timestamps on create are type matches, because the API generates them. The sample id `3fa85f64-5717-4562-b3fc-2c963f66afa6` is exact on the get-by-id interaction. The provider-state endpoint inserts that id before the verifier calls the API.

## How the tests run

Consumer tests each use a fresh Pact mock server. PactNet cannot add another interaction after a mock server has started, and two `GET /tasks` interactions differ only by the response, so they cannot be loaded together. Each interaction is verified on its own, and Pact merges them into the pact file (`overwrite: false` in the library).

The consumer test deletes the pact file first, then writes it again. That drops an interaction you removed from the test. Run the consumer tests and commit the file:

```bash
dotnet test tests/TaskList.ConsumerTests/TaskList.ConsumerTests.csproj
git diff -- pacts
```

Provider verification copies the committed pact into the test output at build time and replays it against Kestrel. `WebApplicationFactory`'s in-memory server is not used here, because the Pact verifier is a native process and can only call a real socket. The API maps `POST /provider-states` only when `ContractTests:ExposeProviderStates` is true. The provider fixture sets that. App settings leave it false, and an integration test checks that the route is absent.

`dotnet test` on the solution runs both projects. They can run in parallel safely: the provider reads the pact copied at build time, and the consumer rewrites the source file. CI then runs `git diff --exit-code -- pacts`. A consumer change you forgot to commit fails the build even if the provider tested the previous file.

## Changing the contract

You must not change the JSON the client depends on without updating the consumer pact in the same change.

Do this:

1. Change `src/TaskList.Client` so it sends or reads the new shape.
2. Update `tests/TaskList.ConsumerTests` so the interaction describes that call. Match generated values with `Match.Type` or `Match.Regex`. Assert exact values only when the client depends on the exact value.
3. If the provider needs data, extend the `a task exists` parameters or add a new state in `ProviderStateEndpoint`. Unknown state names return 500 so the verifier fails loudly.
4. Run `dotnet test`. Commit the regenerated pact file.
5. Say what changed in the pull request contract section.

Adding a response field the client ignores usually does **not** break the existing pact. Pact checks the keys the consumer asked for. Re-run the provider test anyway. Renaming `title`, changing `status` to a number, or changing a status code **does** break it.

## Pact Broker and can-i-deploy

The file is enough for this repository, because the consumer and the provider live together. A broker is how the same gate works when the consumer is another service.

Before the Azure deploy stage:

1. Consumer CI publishes the pact:

   ```bash
   pact-broker publish pacts \
     --consumer-app-version "$GITHUB_SHA" \
     --broker-base-url "$PACT_BROKER_BASE_URL" \
     --broker-token "$PACT_BROKER_TOKEN"
   ```

2. Provider CI verifies from the broker instead of only the file, and publishes the result. In PactNet that is `WithPactBrokerSource` on the verifier, with the provider version set to the commit SHA. This demo keeps `WithFileSource` so tests run with no network. The CD workflow is where the broker becomes mandatory.

3. CD runs, and stops if the answer is no:

   ```bash
   pact-broker can-i-deploy \
     --pacticipant TaskList.Api \
     --version "$GITHUB_SHA" \
     --to-environment production
   ```

`can-i-deploy` is the gate in front of Bicep. A failed verification, or a consumer that has not verified this provider version, blocks the Container App update. The workflow in `.github/workflows/cd.yml` runs that command with the `pactfoundation/pact-cli` image and exits if `PACT_BROKER_BASE_URL` is unset.

Record the broker URL and token as the GitHub secrets named in [AZURE.md](AZURE.md). Do not commit them.
