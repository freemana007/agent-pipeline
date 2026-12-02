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

    // Task 003: this test used to lock in untrimmed titles. It now locks in trimming.
    [Fact]
    public async Task Create_trims_surrounding_whitespace_in_titles()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title = "  Buy milk  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TaskBody>();
        Assert.Equal("Buy milk", created!.Title);

        var fetched = await client.GetFromJsonAsync<TaskBody>($"/tasks/{created.Id}");
        Assert.Equal("Buy milk", fetched!.Title);
    }

    [Fact]
    public async Task Update_trims_surrounding_whitespace_in_titles()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var created = await CreateAsync(client, "Buy milk");

        var response = await client.PatchAsJsonAsync($"/tasks/{created.Id}", new { title = "  Buy oat milk \t" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TaskBody>();
        Assert.Equal("Buy oat milk", updated!.Title);

        var fetched = await client.GetFromJsonAsync<TaskBody>($"/tasks/{created.Id}");
        Assert.Equal("Buy oat milk", fetched!.Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_rejects_a_blank_title(string title)
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var created = await CreateAsync(client, "Keep");

        var response = await client.PatchAsJsonAsync($"/tasks/{created.Id}", new { title });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Title is required.", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Title_length_limit_applies_to_the_trimmed_title()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var atLimit = new string('a', 120);

        var accepted = await client.PostAsJsonAsync("/tasks", new { title = $"   {atLimit}   " });
        var rejected = await client.PostAsJsonAsync("/tasks", new { title = $"   {atLimit}b   " });

        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        Assert.Equal(atLimit, (await accepted.Content.ReadFromJsonAsync<TaskBody>())!.Title);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
    }

    [Fact]
    public async Task Notes_keep_surrounding_whitespace()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title = "Buy milk", notes = "  two litres  " });
        var created = await response.Content.ReadFromJsonAsync<TaskBody>();
        var patched = await client.PatchAsJsonAsync($"/tasks/{created!.Id}", new { notes = "  one litre  " });
        var updated = await patched.Content.ReadFromJsonAsync<TaskBody>();

        Assert.Equal("  two litres  ", created.Notes);
        Assert.Equal("  one litre  ", updated!.Notes);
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
    public async Task List_without_a_status_query_returns_every_state_oldest_first()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var todo = await CreateAsync(client, "Todo", "todo");
        var doing = await CreateAsync(client, "Doing", "doing");
        var done = await CreateAsync(client, "Done", "done");

        var listed = await client.GetFromJsonAsync<List<TaskBody>>("/tasks");

        Assert.NotNull(listed);
        Assert.Equal([todo.Id, doing.Id, done.Id], listed.Select(task => task.Id).ToArray());
    }

    [Fact]
    public async Task List_filters_each_status_and_keeps_oldest_first()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var olderTodo = await CreateAsync(client, "Older todo", "todo");
        var doing = await CreateAsync(client, "Doing", "doing");
        var newerTodo = await CreateAsync(client, "Newer todo", "todo");
        var done = await CreateAsync(client, "Done", "done");

        var todos = await client.GetFromJsonAsync<List<TaskBody>>("/tasks?status=todo");
        var doingTasks = await client.GetFromJsonAsync<List<TaskBody>>("/tasks?status=doing");
        var doneTasks = await client.GetFromJsonAsync<List<TaskBody>>("/tasks?status=DONE");

        Assert.NotNull(todos);
        Assert.Equal([olderTodo.Id, newerTodo.Id], todos.Select(task => task.Id).ToArray());
        Assert.Equal(doing.Id, Assert.Single(doingTasks!).Id);
        Assert.Equal(done.Id, Assert.Single(doneTasks!).Id);
        Assert.DoesNotContain(todos, task => task.Id == doing.Id || task.Id == done.Id);
    }

    [Fact]
    public async Task List_filter_with_no_matches_returns_an_empty_array()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        await CreateAsync(client, "Still todo", "todo");

        var response = await client.GetAsync("/tasks?status=done");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", body.Trim());
    }

    [Theory]
    [InlineData("later")]
    [InlineData("")]
    [InlineData("1")]
    public async Task List_rejects_a_status_query_that_is_not_a_task_state(string status)
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/tasks?status=" + Uri.EscapeDataString(status));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"status\"", body, StringComparison.Ordinal);
        Assert.Contains("Status must be todo, doing, or done.", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Provider_state_endpoint_is_hidden_unless_contract_tests_ask_for_it()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/provider-states", new { state = "no tasks exist" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static Task<TaskBody> CreateAsync(HttpClient client, string title)
    {
        return CreateAsync(client, title, status: null);
    }

    private static async Task<TaskBody> CreateAsync(HttpClient client, string title, string? status)
    {
        var response = await client.PostAsJsonAsync("/tasks", new { title, status });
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
