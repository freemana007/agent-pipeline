using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using TaskList.Api.Tasks;
using TaskList.Domain;
using TaskList.Infrastructure;

namespace TaskList.Api.Contracts;

internal static class ProviderStateEndpoint
{
    public const string Path = "/provider-states";

    public static void MapProviderStates(this WebApplication app)
    {
        if (!app.Configuration.GetValue("ContractTests:ExposeProviderStates", false))
        {
            return;
        }

        TaskLog.ProviderStatesEnabled(app.Logger, Path);

        app.MapPost(Path, HandleAsync).ExcludeFromDescription();
    }

    private static async Task<IResult> HandleAsync(ProviderStateRequest? request, TaskDbContext db, CancellationToken cancellationToken)
    {
        if (request is null
            || string.IsNullOrWhiteSpace(request.State)
            || string.Equals(request.Action, "teardown", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Ok();
        }

        await db.Tasks.ExecuteDeleteAsync(cancellationToken);

        if (string.Equals(request.State, "no tasks exist", StringComparison.Ordinal))
        {
            return Results.Ok();
        }

        if (!string.Equals(request.State, "a task exists", StringComparison.Ordinal))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                detail: $"Unknown provider state '{request.State}'.");
        }

        var idText = ReadString(request.Params, "id");
        if (!Guid.TryParse(idText, out var id))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                detail: "Provider state 'a task exists' requires a guid id parameter.");
        }

        var statusText = ReadString(request.Params, "status");
        var status = Enum.TryParse<TaskState>(statusText, ignoreCase: true, out var parsed) ? parsed : TaskState.Todo;
        var timestamp = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        db.Tasks.Add(new TaskItem
        {
            Id = id,
            Title = ReadString(request.Params, "title") ?? "Buy milk",
            Notes = ReadString(request.Params, "notes") ?? string.Empty,
            Status = status,
            CreatedAt = timestamp,
            UpdatedAt = timestamp,
        });
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok();
    }

    private static string? ReadString(Dictionary<string, JsonElement>? parameters, string key)
    {
        if (parameters is null || !parameters.TryGetValue(key, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private sealed class ProviderStateRequest
    {
        public string? Action { get; set; }

        public string? State { get; set; }

        public Dictionary<string, JsonElement>? Params { get; set; }
    }
}
