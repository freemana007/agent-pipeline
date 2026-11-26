using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TaskList.Infrastructure;

/// <summary>
/// Design-time factory used by <c>dotnet ef</c>. Migrations are generated for SQLite.
/// </summary>
public sealed class TaskDbContextFactory : IDesignTimeDbContextFactory<TaskDbContext>
{
    public TaskDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TaskDbContext>();
        options.UseSqlite("Data Source=tasklist.design.db");
        return new TaskDbContext(options.Options);
    }
}
