using System.Linq.Expressions;

namespace TaskList.Domain;

/// <summary>
/// Task rules written as expressions so EF can translate them and unit tests can compile them.
/// </summary>
public static class TaskQueries
{
    /// <summary>
    /// A task is overdue when it has a due date before <paramref name="today"/> and is not done.
    /// Today is a UTC calendar date supplied by the caller's clock.
    /// </summary>
    public static Expression<Func<TaskItem, bool>> Overdue(DateOnly today)
    {
        return task => task.DueOn != null && task.DueOn < today && task.Status != TaskState.Done;
    }
}
