# Add a due date

Kind: feature

## Goal

A task can carry an optional calendar date, `dueOn`. Callers can list tasks that are overdue.

## Acceptance criteria

- [ ] Create accepts an optional `dueOn` as `YYYY-MM-DD`. Omitted means `null` on the stored task and on the JSON response.
- [ ] A value that is not a calendar date returns `400` problem details naming `dueOn`.
- [ ] PATCH sets `dueOn` when the property is a date, clears it when the property is JSON `null`, and leaves it unchanged when the property is absent. A nullable `DateOnly?` cannot tell "omitted" from "null" by itself. Read the JSON (for example `JsonNode`) or use an explicit optional wrapper.
- [ ] `GET /tasks?overdue=true` returns tasks whose `dueOn` is before today's UTC date and whose status is not `done`. Tasks with a null `dueOn` are not overdue. Today comes from `TimeProvider`, not `DateTime.UtcNow`, so tests can freeze it.
- [ ] `overdue` values other than `true` and `false` return `400`. `false` or omitted means no overdue filter.
- [ ] The response field is `dueOn`: a date string or `null`. Existing fields stay as they are.
- [ ] Add a SQLite EF migration and update `infra/sql/001_initial.sql` with a nullable date column. `dotnet ef migrations has-pending-model-changes` exits 0.
- [ ] Integration tests cover create, omit, invalid date, set, clear, leave-unchanged, and the overdue filter including a done task that is past due.
- [ ] Provider verification still passes. The current pact does not mention `dueOn`. Extra response fields are allowed. Re-run `dotnet test` and commit the pact only if the consumer tests rewrote it.

## Out of scope

- Times, time zones other than a UTC calendar date, reminders, and recurrence.
- Status filtering. That is `001-filter-tasks-by-status.md`. If it has already landed, AND it with `overdue`. Do not implement status filtering in this change.
- Sorting by due date.

## Contract impact

The JSON gains an optional `dueOn` field. `TaskList.Client` may ignore it until a later spec. Do not change the existing pact interactions' expected keys unless the client starts sending or requiring `dueOn`. If the client starts sending `dueOn`, add the interaction and commit the regenerated pact in this change.

`POST /provider-states` does not need to learn `dueOn` unless a new interaction seeds a due date.

## Notes

Put the column on `TaskItem` and map it in `TaskDbContext`. Prefer `DateOnly?` in the model so Azure SQL and SQLite both store a date rather than a timestamp. Mirror the column in `infra/sql/001_initial.sql` (`DATE NULL` is fine). Do not point startup migrations at SQL Server.

List ordering stays oldest `createdAt` first, including inside the overdue subset. Keep that sort in memory.
