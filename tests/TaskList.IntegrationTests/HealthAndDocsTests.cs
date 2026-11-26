using System.Net;
using System.Net.Http.Json;

namespace TaskList.IntegrationTests;

public class HealthAndDocsTests
{
    [Fact]
    public async Task Health_endpoints_report_the_database()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var live = await client.GetFromJsonAsync<HealthBody>("/health/live");
        var ready = await client.GetFromJsonAsync<HealthBody>("/health/ready");
        var health = await client.GetFromJsonAsync<HealthBody>("/health");

        Assert.Equal("Healthy", live!.Status);
        Assert.Empty(live.Checks);
        Assert.Equal("Healthy", ready!.Status);
        Assert.Contains(ready.Checks, check => check.Name == "database" && check.Status == "Healthy");
        Assert.Equal("Healthy", health!.Status);
    }

    [Fact]
    public async Task Service_index_points_at_the_api()
    {
        await using var factory = new TaskApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("/tasks", body, StringComparison.Ordinal);
        Assert.Contains("/health", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Swagger_is_available_in_development_and_hidden_in_testing()
    {
        await using var testing = new TaskApiFactory();
        using var testingClient = testing.CreateClient();
        var hidden = await testingClient.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        await using var development = new TaskApiFactory { EnvironmentName = "Development" };
        using var developmentClient = development.CreateClient();
        var document = await developmentClient.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, document.StatusCode);
        var json = await document.Content.ReadAsStringAsync();
        Assert.Contains("Task List API", json, StringComparison.Ordinal);
        Assert.Contains("/tasks", json, StringComparison.Ordinal);
    }

    private sealed record HealthBody(string Status, IReadOnlyList<HealthCheckBody> Checks);

    private sealed record HealthCheckBody(string Name, string Status);
}
