# Specs ready for an agent

These are written in the same shape as `.github/ISSUE_TEMPLATE/`. An agent should take one open spec, follow `AGENTS.md`, and leave the others alone.

| Spec | Kind | State |
| --- | --- | --- |
| [001-filter-tasks-by-status.md](001-filter-tasks-by-status.md) | Feature | Implemented |
| [002-task-due-dates.md](002-task-due-dates.md) | Feature | Open |
| [003-trim-task-titles.md](003-trim-task-titles.md) | Bug | Open |

`GET /tasks?status=` is already in the API. A due-date change must AND with that filter when both query parameters are present. It must not reimplement status filtering.
