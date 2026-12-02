using Microsoft.EntityFrameworkCore;

using TaskList.Domain;

namespace TaskList.Infrastructure;

public sealed class TaskDbContext : DbContext
{
    public TaskDbContext(DbContextOptions<TaskDbContext> options)
        : base(options)
    {
    }

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var task = modelBuilder.Entity<TaskItem>();
        task.ToTable("Tasks");
        task.HasKey(item => item.Id);
        task.Property(item => item.Title).HasMaxLength(TaskValidation.MaxTitleLength).IsRequired();
        task.Property(item => item.Notes).HasMaxLength(TaskValidation.MaxNotesLength).IsRequired();
        task.Property(item => item.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        task.Property(item => item.DueOn);
        task.Property(item => item.CreatedAt).IsRequired();
        task.Property(item => item.UpdatedAt).IsRequired();
    }
}
