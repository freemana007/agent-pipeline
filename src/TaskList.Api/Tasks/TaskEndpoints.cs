using Microsoft.EntityFrameworkCore;

using TaskList.Domain;
using TaskList.Infrastructure;

namespace TaskList.Api.Tasks;

internal static class TaskEndpoints
{
    public static RouteGroupBuilder MapTaskEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/tasks")
            .WithTags("Tasks");

        group.MapGet("/", ListTasks)
            .WithName("ListTasks")
            .WithSummary("List tasks, oldest first. Optional queries: status (todo, doing, or done) and overdue (true or false).")
            .Produces<IReadOnlyList<TaskResponse>>(StatusCodes.Status200OK)
            .ProducesValidationProblem();

        group.MapPost("/", CreateTask)
            .WithName("CreateTask")
            .WithSummary("Create a task. Leading and trailing whitespace is trimmed from the title. dueOn is an optional YYYY-MM-DD date.")
            .Produces<TaskResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapGet("/{id:guid}", GetTask)
            .WithName("GetTask")
            .WithSummary("Get one task by id.")
            .Produces<TaskResponse>(StatusCodes.Status200OK)
            .Produces<ErrorBody>(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", UpdateTask)
            .WithName("UpdateTask")
            .WithSummary("Update any of title, notes, status, or dueOn. Send dueOn as null to clear it; omit it to leave it unchanged.")
            .Produces<TaskResponse>(StatusCodes.Status200OK)
            .Produces<ErrorBody>(StatusCodes.Status404NotFound)
            .ProducesValidationProblem();

        group.MapDelete("/{id:guid}", DeleteTask)
            .WithName("DeleteTask")
            .WithSummary("Delete a task.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ErrorBody>(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> ListTasks(
        string? status,
        string? overdue,
        TaskDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var errors = TaskValidation.ValidateListQuery(status, overdue, out var statusFilter, out var overdueOnly);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var query = db.Tasks.AsNoTracking();
        if (statusFilter is TaskState required)
        {
            query = query.Where(task => task.Status == required);
        }

        if (overdueOnly)
        {
            var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
            query = query.Where(TaskQueries.Overdue(today));
        }

        // SQLite cannot translate DateTimeOffset in ORDER BY. Sort the filtered rows in memory.
        var tasks = await query.ToListAsync(cancellationToken);
        var ordered = tasks
            .OrderBy(task => task.CreatedAt)
            .ThenBy(task => task.Id)
            .Select(TaskResponse.From)
            .ToList();

        return Results.Ok(ordered);
    }

    private static async Task<IResult> CreateTask(
        CreateTaskRequest request,
        TaskDbContext db,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var title = TaskValidation.NormalizeTitle(request.Title);
        var dueOn = DueOnField.Text(request.DueOn);
        var errors = TaskValidation.ValidateCreate(title, request.Notes, dueOn);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var now = time.GetUtcNow();
        var item = new TaskItem
        {
            Id = Guid.NewGuid(),
            Title = title!,
            Notes = request.Notes ?? string.Empty,
            Status = request.Status ?? TaskState.Todo,
            DueOn = dueOn is null ? null : TaskValidation.ParseDueOn(dueOn),
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Tasks.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        TaskLog.Created(loggerFactory.CreateLogger("TaskList.Api.Tasks"), item.Id, item.Status);
        return Results.Created($"/tasks/{item.Id}", TaskResponse.From(item));
    }

    private static async Task<IResult> GetTask(Guid id, TaskDbContext db, CancellationToken cancellationToken)
    {
        var item = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(task => task.Id == id, cancellationToken);
        return item is null
            ? Results.NotFound(new ErrorBody("Task not found."))
            : Results.Ok(TaskResponse.From(item));
    }

    private static async Task<IResult> UpdateTask(
        Guid id,
        UpdateTaskRequest request,
        TaskDbContext db,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var dueOnPresent = DueOnField.IsPresent(request.DueOn);
        var anyField = request.Title is not null || request.Notes is not null || request.Status is not null || dueOnPresent;
        var title = TaskValidation.NormalizeTitle(request.Title);
        var dueOn = DueOnField.Text(request.DueOn);
        var errors = TaskValidation.ValidateUpdate(title, request.Notes, anyField, dueOn);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var item = await db.Tasks.FirstOrDefaultAsync(task => task.Id == id, cancellationToken);
        if (item is null)
        {
            return Results.NotFound(new ErrorBody("Task not found."));
        }

        if (title is not null)
        {
            item.Title = title;
        }

        if (request.Notes is not null)
        {
            item.Notes = request.Notes;
        }

        if (request.Status is not null)
        {
            item.Status = request.Status.Value;
        }

        if (dueOnPresent)
        {
            item.DueOn = dueOn is null ? null : TaskValidation.ParseDueOn(dueOn);
        }

        item.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        TaskLog.Updated(loggerFactory.CreateLogger("TaskList.Api.Tasks"), item.Id);
        return Results.Ok(TaskResponse.From(item));
    }

    private static async Task<IResult> DeleteTask(
        Guid id,
        TaskDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var item = await db.Tasks.FirstOrDefaultAsync(task => task.Id == id, cancellationToken);
        if (item is null)
        {
            return Results.NotFound(new ErrorBody("Task not found."));
        }

        db.Tasks.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
        TaskLog.Deleted(loggerFactory.CreateLogger("TaskList.Api.Tasks"), item.Id);
        return Results.NoContent();
    }
}
