# Filter tasks by status

Kind: feature

## Goal

`GET /tasks` accepts an optional `status` query and returns only tasks in that state. Callers that omit the query still receive every task, oldest first.

## Acceptance criteria

- [ ] `GET /tasks` with no query is unchanged: all tasks, oldest `createdAt` first, then `id`.
- [ ] `GET /tasks?status=todo`, `status=doing`, and `status=done` each return only tasks in that state, still oldest first.
- [ ] A status that is not one of those three returns `400` problem details. The body names `status`.
- [ ] A filter that matches nothing returns `200` and `[]`, not `404`.
- [ ] Integration tests cover all three values, the empty match, the missing query, and the invalid value.
- [ ] Existing Pact interactions call `GET /tasks` with no query. They still verify. Do not edit them unless `TaskList.Client` grows a method that sends `status`.

## Out of scope

- Filtering by more than one status, by title text, or by due date.
- Pagination, sorting parameters, and changing the default order.
- Implementing due dates. That is `002-task-due-dates.md`.
- If the overdue query already exists when you start, keep it and AND it with `status`. Do not build overdue yourself.

## Contract impact

No change for the current consumer. `TaskList.Client.ListTasksAsync` calls `GET /tasks` with no query, and that interaction must keep returning the full list. If you add a client method that sends `status`, add a Pact interaction in the same change and commit the regenerated pact. Do not hand-edit `pacts/TaskList.Client-TaskList.Api.json`.

## Notes

Today the API ignores unknown query keys, so `?status=done` currently returns every task. There is no test locking that ignore behaviour. Add the filter in `src/TaskList.Api/Tasks/TaskEndpoints.cs`. Reuse `TaskState` and the camel-case JSON converter. Invalid values should fail before the database query.

SQLite cannot translate `DateTimeOffset` in `ORDER BY`. Keep the in-memory sort that is already in `ListTasks`.
