using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TaskList.Infrastructure;

internal sealed class DatabaseMigrationHostedService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<DatabaseOptions> _options;
    private readonly ILogger<DatabaseMigrationHostedService> _logger;

    public DatabaseMigrationHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<DatabaseOptions> options,
        ILogger<DatabaseMigrationHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var database = _options.Value;
        DatabaseConfiguration.EnsureMigrationsAreSafe(database);

        if (!database.ApplyMigrationsOnStartup)
        {
            MigrationLog.Skipped(_logger, database.Provider);
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TaskDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        MigrationLog.Applied(_logger, database.Provider);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

internal static partial class MigrationLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Skipping EF Core migrations on startup for provider {DatabaseProvider}")]
    public static partial void Skipped(ILogger logger, string databaseProvider);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Applied EF Core migrations for provider {DatabaseProvider}")]
    public static partial void Applied(ILogger logger, string databaseProvider);
}
