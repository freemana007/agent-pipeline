using System.Linq.Expressions;

namespace TaskList.Domain;

public static class TaskQueries
{
    // STUB for the failing-tests commit.
    public static Expression<Func<TaskItem, bool>> Overdue(DateOnly today) => task => false;
}
