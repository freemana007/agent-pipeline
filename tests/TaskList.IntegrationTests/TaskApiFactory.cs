using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using TaskList.Infrastructure;

namespace TaskList.IntegrationTests;

public sealed class TaskApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly AdvancingTimeProvider _time = new();

    public TaskApiFactory()
    {
        _connection.Open();
    }

    public string EnvironmentName { get; init; } = "Testing";

    public TimeProvider Time => _time;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["Database:ConnectionString"] = "Data Source=:memory:",
                ["Database:ApplyMigrationsOnStartup"] = "true",
                ["ContractTests:ExposeProviderStates"] = "false",
            });
        });
        builder.ConfigureTestServices(services =>
        {
            var descriptors = services.Where(descriptor =>
                descriptor.ServiceType == typeof(DbContextOptions<TaskDbContext>)
                || descriptor.ServiceType == typeof(DbContextOptions)
                || descriptor.ServiceType == typeof(TaskDbContext)).ToList();
            foreach (var descriptor in descriptors)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<TaskDbContext>(options => options.UseSqlite(_connection));

            var time = services.SingleOrDefault(descriptor => descriptor.ServiceType == typeof(TimeProvider));
            if (time is not null)
            {
                services.Remove(time);
            }

            services.AddSingleton<TimeProvider>(_time);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }

    private sealed class AdvancingTimeProvider : TimeProvider
    {
        private long _ticks = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).UtcTicks;

        public override DateTimeOffset GetUtcNow()
        {
            var ticks = Interlocked.Add(ref _ticks, TimeSpan.TicksPerSecond);
            return new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }
}
