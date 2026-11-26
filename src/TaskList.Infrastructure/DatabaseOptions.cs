namespace TaskList.Infrastructure;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public string Provider { get; set; } = "Sqlite";

    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// Apply the checked-in EF migrations on startup. Safe for SQLite only.
    /// Production Azure SQL sets this to false and applies schema out of band.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; set; } = true;
}
