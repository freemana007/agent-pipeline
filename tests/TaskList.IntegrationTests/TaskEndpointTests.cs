using System.Net;
using System.Net.Http.Json;

namespace TaskList.IntegrationTests;

public class TaskEndpointTests
{
    [Fact]
    public async Task Create_list_get_update_and_delete_a_task()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var createdResponse = await client.PostAsJsonAsync("/tasks", new { title = "Write the factory guide", notes = "Short." });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var created = await createdResponse.Content.ReadFromJsonAsync<TaskBody>();
        Assert.NotNull(created);
        Assert.Equal("Write the factory guide", created.Title);
        Assert.Equal("Short.", created.Notes);
        Assert.Equal("todo", created.Status);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal($"/tasks/{created.Id}", createdResponse.Headers.Location?.ToString());

        var listed = await client.GetFromJsonAsync<List<TaskBody>>("/tasks");
        Assert.NotNull(listed);
        Assert.Contains(listed, task => task.Id == created.Id);

        var fetched = await client.GetFromJsonAsync<TaskBody>($"/tasks/{created.Id}");
        Assert.Equal(created.Id, fetched!.Id);

        var updatedResponse = await client.PatchAsJsonAsync($"/tasks/{created.Id}", new { status = "doing", notes = "In review." });
        Assert.Equal(HttpStatusCode.OK, updatedResponse.StatusCode);
        var updated = await updatedResponse.Content.ReadFromJsonAsync<TaskBody>();
        Assert.Equal("doing", updated!.Status);
        Assert.Equal("In review.", updated.Notes);
        Assert.Equal(created.Title, updated.Title);
        Assert.True(updated.UpdatedAt > created.UpdatedAt);

        var deleted = await client.DeleteAsync($"/tasks/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var missing = await client.GetAsync($"/tasks/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task List_returns_tasks_oldest_first()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var first = await CreateAsync(client, "First");
        var second = await CreateAsync(client, "Second");

        var listed = await client.GetFromJsonAsync<List<TaskBody>>("/tasks");

        Assert.NotNull(listed);
        Assert.Equal([first.Id, second.Id], listed.Select(task => task.Id).ToArray());
        Assert.True(listed[0].CreatedAt < listed[1].CreatedAt);
    }

    [Fact]
    public async Task Create_preserves_surrounding_whitespace_in_titles()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title = "  Buy milk  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TaskBody>();
        Assert.Equal("  Buy milk  ", created!.Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_rejects_a_blank_title(string title)
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Title is required.", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_can_start_in_a_non_default_status()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title = "Already done", status = "done" });

        var created = await response.Content.ReadFromJsonAsync<TaskBody>();
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("done", created!.Status);
    }

    [Theory]
    [InlineData("Testing")]
    [InlineData("Development")]
    public async Task Create_rejects_an_unknown_status(string environment)
    {
        await using var factory = new TaskApiFactory { EnvironmentName = environment };
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title = "Nope", status = "later" });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invalid", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Update_requires_a_field_and_missing_tasks_are_not_found()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var id = Guid.NewGuid();

        var missing = await client.PatchAsJsonAsync($"/tasks/{id}", new { title = "Ghost" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var created = await CreateAsync(client, "Keep");
        var empty = await client.PatchAsJsonAsync($"/tasks/{created.Id}", new { });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        var deleted = await client.DeleteAsync($"/tasks/{id}");
        Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
    }

    [Fact]
    public async Task Unknown_task_id_shape_is_not_found()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/tasks/not-a-guid");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Provider_state_endpoint_is_hidden_unless_contract_tests_ask_for_it()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/provider-states", new { state = "no tasks exist" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<TaskBody> CreateAsync(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync("/tasks", new { title });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<TaskBody>();
        return body ?? throw new InvalidOperationException("Expected a task body.");
    }

    private sealed record TaskBody(
        Guid Id,
        string Title,
        string Notes,
        string Status,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt);
}
