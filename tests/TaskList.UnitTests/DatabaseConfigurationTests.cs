using Microsoft.EntityFrameworkCore;

using TaskList.Infrastructure;

namespace TaskList.UnitTests;

public class DatabaseConfigurationTests
{
    [Fact]
    public void Sqlite_is_the_local_provider()
    {
        var options = new DbContextOptionsBuilder<TaskDbContext>();

        DatabaseConfiguration.ConfigureProvider(options, new DatabaseOptions
        {
            Provider = "Sqlite",
            ConnectionString = "Data Source=:memory:",
        });

        Assert.Contains(options.Options.Extensions, extension => extension.GetType().Name.Contains("Sqlite", StringComparison.Ordinal));
    }

    [Fact]
    public void SqlServer_is_the_production_provider()
    {
        var options = new DbContextOptionsBuilder<TaskDbContext>();

        DatabaseConfiguration.ConfigureProvider(options, new DatabaseOptions
        {
            Provider = "SqlServer",
            ConnectionString = "Server=tcp:example.database.windows.net;Database=tasklist;User ID=app;Password=placeholder;Encrypt=True;",
        });

        Assert.Contains(options.Options.Extensions, extension => extension.GetType().Name.Contains("SqlServer", StringComparison.Ordinal));
    }

    [Fact]
    public void Unknown_provider_is_rejected()
    {
        var options = new DbContextOptionsBuilder<TaskDbContext>();

        var error = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConfiguration.ConfigureProvider(options, new DatabaseOptions
            {
                Provider = "Postgres",
                ConnectionString = "Host=localhost",
            }));

        Assert.Contains("Postgres", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SqlServer_startup_migrations_are_refused()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConfiguration.EnsureMigrationsAreSafe(new DatabaseOptions
            {
                Provider = "SqlServer",
                ConnectionString = "Server=tcp:example.database.windows.net;",
                ApplyMigrationsOnStartup = true,
            }));

        Assert.Contains("SQLite", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SqlServer_without_startup_migrations_is_allowed()
    {
        var exception = Record.Exception(() =>
            DatabaseConfiguration.EnsureMigrationsAreSafe(new DatabaseOptions
            {
                Provider = "SqlServer",
                ConnectionString = "Server=tcp:example.database.windows.net;",
                ApplyMigrationsOnStartup = false,
            }));

        Assert.Null(exception);
    }

    [Fact]
    public void Azure_sql_bootstrap_script_creates_the_tasks_table()
    {
        var root = RepoRoot();
        var sql = File.ReadAllText(Path.Combine(root, "infra", "sql", "001_initial.sql"));

        Assert.Contains("CREATE TABLE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Tasks", sql, StringComparison.Ordinal);
        Assert.Contains("Title", sql, StringComparison.Ordinal);
        Assert.Contains("Status", sql, StringComparison.Ordinal);
        Assert.Contains("CreatedAt", sql, StringComparison.Ordinal);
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
