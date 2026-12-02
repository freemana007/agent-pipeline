using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TaskList.IntegrationTests;

// The test clock starts at 2026-01-01T00:00:00Z, so "today" is 2026-01-01 in every test here.
public class TaskDueDateTests
{
    [Fact]
    public async Task Create_with_a_due_date_returns_and_stores_it()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title = "File taxes", dueOn = "2026-03-31" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync(response);
        Assert.Equal("2026-03-31", created.GetProperty("dueOn").GetString());

        var fetched = await GetAsync(client, created.GetProperty("id").GetGuid());
        Assert.Equal("2026-03-31", fetched.GetProperty("dueOn").GetString());
    }

    [Fact]
    public async Task Create_without_a_due_date_returns_null_and_keeps_existing_fields()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/tasks", new { title = "Buy milk" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync(response);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("dueOn").ValueKind);
        string[] expectedFields = ["id", "title", "notes", "status", "createdAt", "updatedAt", "dueOn"];
        Assert.Equal(
            expectedFields.Order(StringComparer.Ordinal),
            created.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));

        var fetched = await GetAsync(client, created.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, fetched.GetProperty("dueOn").ValueKind);
    }

    [Theory]
    [InlineData("\"2026-02-30\"")]
    [InlineData("\"31/03/2026\"")]
    [InlineData("\"next week\"")]
    [InlineData("20260331")]
    [InlineData("true")]
    public async Task Create_rejects_a_due_date_that_is_not_a_calendar_date(string dueOnJson)
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await PostRawAsync(client, "/tasks", $$"""{ "title": "File taxes", "dueOn": {{dueOnJson}} }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadAsync(response);
        Assert.True(problem.GetProperty("errors").TryGetProperty("dueOn", out _));
    }

    [Fact]
    public async Task Update_sets_a_due_date()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var id = await CreateAsync(client, "File taxes", dueOnJson: null);

        var response = await PatchRawAsync(client, id, """{ "dueOn": "2026-04-15" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2026-04-15", (await ReadAsync(response)).GetProperty("dueOn").GetString());
        Assert.Equal("2026-04-15", (await GetAsync(client, id)).GetProperty("dueOn").GetString());
    }

    [Fact]
    public async Task Update_clears_a_due_date_when_it_is_json_null()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var id = await CreateAsync(client, "File taxes", dueOnJson: "\"2026-03-31\"");

        var response = await PatchRawAsync(client, id, """{ "dueOn": null }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await ReadAsync(response)).GetProperty("dueOn").ValueKind);
        Assert.Equal(JsonValueKind.Null, (await GetAsync(client, id)).GetProperty("dueOn").ValueKind);
    }

    [Fact]
    public async Task Update_leaves_the_due_date_unchanged_when_it_is_absent()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var id = await CreateAsync(client, "File taxes", dueOnJson: "\"2026-03-31\"");

        var response = await PatchRawAsync(client, id, """{ "title": "File the taxes" }""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await ReadAsync(response);
        Assert.Equal("File the taxes", updated.GetProperty("title").GetString());
        Assert.Equal("2026-03-31", updated.GetProperty("dueOn").GetString());
        Assert.Equal("2026-03-31", (await GetAsync(client, id)).GetProperty("dueOn").GetString());
    }

    [Fact]
    public async Task Update_rejects_a_due_date_that_is_not_a_calendar_date()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var id = await CreateAsync(client, "File taxes", dueOnJson: "\"2026-03-31\"");

        var response = await PatchRawAsync(client, id, """{ "dueOn": "2026-02-30" }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadAsync(response)).GetProperty("errors").TryGetProperty("dueOn", out _));
        Assert.Equal("2026-03-31", (await GetAsync(client, id)).GetProperty("dueOn").GetString());
    }

    [Fact]
    public async Task Overdue_filter_returns_tasks_due_before_today_that_are_not_done_oldest_first()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        var pastTodo = await CreateAsync(client, "Past, todo", "\"2025-12-31\"");
        var dueToday = await CreateAsync(client, "Due today", "\"2026-01-01\"");
        var noDate = await CreateAsync(client, "No due date", dueOnJson: null);
        var pastDone = await CreateAsync(client, "Past, done", "\"2025-12-30\"", status: "done");
        var pastDoing = await CreateAsync(client, "Past, doing", "\"2025-06-01\"", status: "doing");
        var future = await CreateAsync(client, "Future", "\"2026-02-01\"");

        var overdue = await ListIdsAsync(client, "/tasks?overdue=true");
        var notFiltered = await ListIdsAsync(client, "/tasks?overdue=false");
        var omitted = await ListIdsAsync(client, "/tasks");

        Assert.Equal([pastTodo, pastDoing], overdue);
        Guid[] everything = [pastTodo, dueToday, noDate, pastDone, pastDoing, future];
        Assert.Equal(everything, notFiltered);
        Assert.Equal(everything, omitted);
    }

    [Fact]
    public async Task Overdue_filter_combines_with_the_status_filter()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();
        await CreateAsync(client, "Past, todo", "\"2025-12-31\"");
        var pastDoing = await CreateAsync(client, "Past, doing", "\"2025-06-01\"", status: "doing");
        await CreateAsync(client, "Future, doing", "\"2026-02-01\"", status: "doing");

        var overdueDoing = await ListIdsAsync(client, "/tasks?overdue=true&status=doing");
        var overdueDone = await ListIdsAsync(client, "/tasks?status=done&overdue=true");

        Assert.Equal([pastDoing], overdueDoing);
        Assert.Empty(overdueDone);
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("1")]
    [InlineData("")]
    public async Task Overdue_filter_rejects_values_other_than_true_or_false(string overdue)
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/tasks?overdue=" + Uri.EscapeDataString(overdue));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadAsync(response);
        Assert.Equal("Overdue must be true or false.", problem.GetProperty("errors").GetProperty("overdue")[0].GetString());
    }

    private static async Task<Guid> CreateAsync(HttpClient client, string title, string? dueOnJson, string status = "todo")
    {
        var dueOn = dueOnJson ?? "null";
        var response = await PostRawAsync(
            client,
            "/tasks",
            $$"""{ "title": "{{title}}", "status": "{{status}}", "dueOn": {{dueOn}} }""");
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"/tasks/{id}");
        response.EnsureSuccessStatusCode();
        return await ReadAsync(response);
    }

    private static async Task<Guid[]> ListIdsAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        var list = await ReadAsync(response);
        return list.EnumerateArray().Select(task => task.GetProperty("id").GetGuid()).ToArray();
    }

    private static Task<HttpResponseMessage> PostRawAsync(HttpClient client, string path, string json)
    {
        return client.PostAsync(path, new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
    }

    private static Task<HttpResponseMessage> PatchRawAsync(HttpClient client, Guid id, string json)
    {
        return client.PatchAsync($"/tasks/{id}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
