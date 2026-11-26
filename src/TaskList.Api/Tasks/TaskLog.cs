using TaskList.Domain;

namespace TaskList.Api.Tasks;

internal static partial class TaskLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Created task {TaskId} with status {Status}")]
    public static partial void Created(ILogger logger, Guid taskId, TaskState status);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Updated task {TaskId}")]
    public static partial void Updated(ILogger logger, Guid taskId);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Deleted task {TaskId}")]
    public static partial void Deleted(ILogger logger, Guid taskId);

    [LoggerMessage(EventId = 10, Level = LogLevel.Information, Message = "Task List API starting with database provider {DatabaseProvider}")]
    public static partial void Starting(ILogger logger, string databaseProvider);

    [LoggerMessage(EventId = 11, Level = LogLevel.Warning, Message = "Provider state endpoint is enabled at {Path}. Leave ContractTests:ExposeProviderStates false in production.")]
    public static partial void ProviderStatesEnabled(ILogger logger, string path);

    [LoggerMessage(EventId = 12, Level = LogLevel.Error, Message = "Unhandled exception while handling {Method} {Path}")]
    public static partial void Unhandled(ILogger logger, Exception exception, string method, string path);
}
