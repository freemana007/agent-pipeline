using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using TaskList.Api.Hosting;

namespace TaskList.ProviderTests;

public sealed class ProviderFixture : IDisposable
{
    private readonly WebApplication _app;
    private readonly string _databasePath;

    public ProviderFixture()
    {
        Environment.SetEnvironmentVariable("PACT_DO_NOT_TRACK", "true");
        _databasePath = Path.Combine(Path.GetTempPath(), $"tasklist-pact-{Guid.NewGuid():N}.db");
        var contentRoot = Path.Combine(RepoRoot(), "src", "TaskList.Api");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = [],
            EnvironmentName = "Testing",
            ContentRootPath = contentRoot,
            ApplicationName = "TaskList.Api",
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Provider"] = "Sqlite",
            ["Database:ConnectionString"] = $"Data Source={_databasePath}",
            ["Database:ApplyMigrationsOnStartup"] = "true",
            ["ContractTests:ExposeProviderStates"] = "true",
        });
        builder.AddTaskList();

        _app = builder.Build();
        _app.UseTaskList();
        _app.Start();

        var addresses = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        var address = addresses?.Addresses.Single() ?? throw new InvalidOperationException("Provider host did not bind a URL.");
        ServerUri = new Uri(address);
    }

    public Uri ServerUri { get; }

    public void Dispose()
    {
        _app.DisposeAsync().AsTask().GetAwaiter().GetResult();
        TryDelete(_databasePath);
        TryDelete(_databasePath + "-wal");
        TryDelete(_databasePath + "-shm");
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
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
