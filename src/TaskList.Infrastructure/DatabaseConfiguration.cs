using Microsoft.EntityFrameworkCore;

namespace TaskList.Infrastructure;

public static class DatabaseConfiguration
{
    public static bool IsSqlite(string? provider)
    {
        return string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSqlServer(string? provider)
    {
        return string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase);
    }

    public static void ConfigureProvider(DbContextOptionsBuilder options, DatabaseOptions database)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(database);

        if (IsSqlServer(database.Provider))
        {
            options.UseSqlServer(database.ConnectionString);
            return;
        }

        if (IsSqlite(database.Provider))
        {
            options.UseSqlite(database.ConnectionString);
            return;
        }

        throw new InvalidOperationException(
            $"Unsupported database provider '{database.Provider}'. Expected 'Sqlite' or 'SqlServer'.");
    }

    public static void EnsureMigrationsAreSafe(DatabaseOptions database)
    {
        ArgumentNullException.ThrowIfNull(database);

        if (database.ApplyMigrationsOnStartup && IsSqlServer(database.Provider))
        {
            throw new InvalidOperationException(
                "The checked-in EF Core migrations target SQLite and cannot be applied to SQL Server. " +
                "Set Database:ApplyMigrationsOnStartup to false and apply infra/sql/001_initial.sql " +
                "(or a SQL Server migration bundle) before serving traffic. See docs/AZURE.md.");
        }
    }
}
