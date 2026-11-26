using TaskList.Domain;

namespace TaskList.Api.Tasks;

public sealed class CreateTaskRequest
{
    public string? Title { get; set; }

    public string? Notes { get; set; }

    public TaskState? Status { get; set; }
}

public sealed class UpdateTaskRequest
{
    public string? Title { get; set; }

    public string? Notes { get; set; }

    public TaskState? Status { get; set; }
}

public sealed record TaskResponse(
    Guid Id,
    string Title,
    string Notes,
    TaskState Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static TaskResponse From(TaskItem item)
    {
        return new TaskResponse(item.Id, item.Title, item.Notes, item.Status, item.CreatedAt, item.UpdatedAt);
    }
}

public sealed record ErrorBody(string Error);
