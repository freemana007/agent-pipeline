using System.Net;
using System.Text.Json;

using PactNet;

using TaskList.Client;

using Match = PactNet.Matchers.Match;

namespace TaskList.ConsumerTests;

public class TaskListClientContractTests
{
    static TaskListClientContractTests()
    {
        Environment.SetEnvironmentVariable("PACT_DO_NOT_TRACK", "true");
    }

    private const string SampleId = "3fa85f64-5717-4562-b3fc-2c963f66afa6";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public async Task List_create_and_get_match_the_published_contract()
    {
        var pactPath = Path.Combine(RepoRoot(), "pacts", "TaskList.Client-TaskList.Api.json");
        if (File.Exists(pactPath))
        {
            File.Delete(pactPath);
        }

        var id = Guid.Parse(SampleId);
        var taskShape = new
        {
            id = SampleId,
            title = "Buy milk",
            notes = "",
            status = Match.Regex("todo", "^(todo|doing|done)$"),
            createdAt = Match.Type("2026-01-01T00:00:00+00:00"),
            updatedAt = Match.Type("2026-01-01T00:00:00+00:00"),
        };

        await Verify(
            pact => pact
                .UponReceiving("a request to list tasks when none exist")
                    .Given("no tasks exist")
                    .WithRequest(HttpMethod.Get, "/tasks")
                .WillRespond()
                    .WithStatus(HttpStatusCode.OK)
                    .WithHeader("Content-Type", "application/json; charset=utf-8")
                    .WithJsonBody(Array.Empty<object>()),
            async ctx =>
            {
                var tasks = await ClientFor(ctx.MockServerUri).ListTasksAsync();
                Assert.Empty(tasks);
            });

        await Verify(
            pact => pact
                .UponReceiving("a request to create a task")
                    .Given("no tasks exist")
                    .WithRequest(HttpMethod.Post, "/tasks")
                    .WithHeader("Content-Type", "application/json; charset=utf-8")
                    .WithJsonBody(new { title = "Buy milk", notes = "2 litres" })
                .WillRespond()
                    .WithStatus(HttpStatusCode.Created)
                    .WithHeader("Content-Type", "application/json; charset=utf-8")
                    .WithJsonBody(new
                    {
                        id = Match.Type(SampleId),
                        title = "Buy milk",
                        notes = "2 litres",
                        status = "todo",
                        createdAt = Match.Type("2026-01-01T00:00:00+00:00"),
                        updatedAt = Match.Type("2026-01-01T00:00:00+00:00"),
                    }),
            async ctx =>
            {
                var created = await ClientFor(ctx.MockServerUri).CreateTaskAsync(new NewTask("Buy milk", "2 litres"));
                Assert.Equal("Buy milk", created.Title);
                Assert.Equal("2 litres", created.Notes);
                Assert.Equal("todo", created.Status);
                Assert.NotEqual(Guid.Empty, created.Id);
            });

        await Verify(
            pact => pact
                .UponReceiving("a request to list tasks when one exists")
                    .Given("a task exists", new Dictionary<string, string>
                    {
                        ["id"] = SampleId,
                        ["title"] = "Buy milk",
                        ["notes"] = "",
                        ["status"] = "todo",
                    })
                    .WithRequest(HttpMethod.Get, "/tasks")
                .WillRespond()
                    .WithStatus(HttpStatusCode.OK)
                    .WithHeader("Content-Type", "application/json; charset=utf-8")
                    .WithJsonBody(new[] { taskShape }),
            async ctx =>
            {
                var tasks = await ClientFor(ctx.MockServerUri).ListTasksAsync();
                var task = Assert.Single(tasks);
                Assert.Equal(id, task.Id);
                Assert.Equal("Buy milk", task.Title);
                Assert.Equal("todo", task.Status);
            });

        await Verify(
            pact => pact
                .UponReceiving("a request for a task by id")
                    .Given("a task exists", new Dictionary<string, string>
                    {
                        ["id"] = SampleId,
                        ["title"] = "Buy milk",
                        ["notes"] = "",
                        ["status"] = "todo",
                    })
                    .WithRequest(HttpMethod.Get, $"/tasks/{SampleId}")
                .WillRespond()
                    .WithStatus(HttpStatusCode.OK)
                    .WithHeader("Content-Type", "application/json; charset=utf-8")
                    .WithJsonBody(taskShape),
            async ctx =>
            {
                var task = await ClientFor(ctx.MockServerUri).GetTaskAsync(id);
                Assert.NotNull(task);
                Assert.Equal(id, task.Id);
                Assert.Equal("Buy milk", task.Title);
            });

        await Verify(
            pact => pact
                .UponReceiving("a request for a task that does not exist")
                    .Given("no tasks exist")
                    .WithRequest(HttpMethod.Get, $"/tasks/{SampleId}")
                .WillRespond()
                    .WithStatus(HttpStatusCode.NotFound),
            async ctx =>
            {
                var task = await ClientFor(ctx.MockServerUri).GetTaskAsync(id);
                Assert.Null(task);
            });
    }

    private static async Task Verify(Action<IPactBuilderV4> arrange, Func<IConsumerContext, Task> act)
    {
        // A fresh builder per interaction. PactNet cannot add interactions after the mock server starts,
        // and WritePactFile merges into the pact file on disk.
        var config = new PactConfig
        {
            PactDir = Path.Combine(RepoRoot(), "pacts"),
            LogLevel = PactLogLevel.Warn,
            DefaultJsonSettings = JsonOptions,
        };
        var pact = Pact.V4("TaskList.Client", "TaskList.Api", config).WithHttpInteractions();
        arrange(pact);
        await pact.VerifyAsync(act);
    }

    private static TaskListClient ClientFor(Uri baseAddress)
    {
        return new TaskListClient(new HttpClient { BaseAddress = baseAddress });
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TaskList.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not find TaskList.sln from " + AppContext.BaseDirectory);
    }
}
