using System.Text.Json;

using TaskList.Domain;

namespace TaskList.Api.Tasks;

public sealed class CreateTaskRequest
{
    public string? Title { get; set; }

    public string? Notes { get; set; }

    public TaskState? Status { get; set; }

    /// <summary>
    /// A YYYY-MM-DD date, JSON null, or absent. Kept as raw JSON so absent and null can be told apart
    /// and a malformed value becomes a validation error instead of a binding failure.
    /// </summary>
    public JsonElement DueOn { get; set; }
}

public sealed class UpdateTaskRequest
{
    public string? Title { get; set; }

    public string? Notes { get; set; }

    public TaskState? Status { get; set; }

    /// <summary>
    /// A YYYY-MM-DD date, JSON null, or absent. Kept as raw JSON so absent and null can be told apart
    /// and a malformed value becomes a validation error instead of a binding failure.
    /// </summary>
    public JsonElement DueOn { get; set; }
}

public sealed record TaskResponse(
    Guid Id,
    string Title,
    string Notes,
    TaskState Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateOnly? DueOn)
{
    public static TaskResponse From(TaskItem item)
    {
        return new TaskResponse(item.Id, item.Title, item.Notes, item.Status, item.CreatedAt, item.UpdatedAt, item.DueOn);
    }
}

/// <summary>
/// Reads the raw <c>dueOn</c> property of a request body.
/// </summary>
internal static class DueOnField
{
    public static bool IsPresent(JsonElement value) => value.ValueKind != JsonValueKind.Undefined;

    /// <summary>
    /// Null when the property is absent or JSON null. A non-string value is returned as its raw JSON so validation rejects it.
    /// </summary>
    public static string? Text(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            _ => value.GetRawText(),
        };
    }
}

public sealed record ErrorBody(string Error);
