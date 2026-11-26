# Specs ready for an agent

These are written in the same shape as `.github/ISSUE_TEMPLATE/`. An agent should take one spec, follow `AGENTS.md`, and leave the others alone.

| Spec | Kind |
| --- | --- |
| [001-filter-tasks-by-status.md](001-filter-tasks-by-status.md) | Feature |
| [002-task-due-dates.md](002-task-due-dates.md) | Feature |
| [003-trim-task-titles.md](003-trim-task-titles.md) | Bug |

They are independent. If two of them land, status filtering and the overdue query combine with AND. Each spec says that. Neither spec implements the other.
