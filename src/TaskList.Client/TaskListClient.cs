using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TaskList.Client;

/// <summary>
/// Typed client for the task-list API. The caller owns the <see cref="HttpClient"/> lifetime.
/// This assembly is the example consumer used by the Pact tests. It does not reference the API project.
/// </summary>
public sealed class TaskListClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;

    public TaskListClient(HttpClient http)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
    }

    public async Task<IReadOnlyList<TaskDto>> ListTasksAsync(CancellationToken cancellationToken = default)
    {
        var tasks = await _http.GetFromJsonAsync<List<TaskDto>>("/tasks", JsonOptions, cancellationToken);
        return tasks ?? [];
    }

    public async Task<TaskDto> CreateTaskAsync(NewTask task, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);

        using var response = await _http.PostAsJsonAsync("/tasks", task, JsonOptions, cancellationToken);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<TaskDto>(JsonOptions, cancellationToken);
        return created ?? throw new InvalidOperationException("Task API returned an empty create response.");
    }

    public async Task<TaskDto?> GetTaskAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync(new Uri($"/tasks/{id}", UriKind.Relative), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TaskDto>(JsonOptions, cancellationToken);
    }
}
