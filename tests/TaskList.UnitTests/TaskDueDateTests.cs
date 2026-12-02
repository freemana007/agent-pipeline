using TaskList.Domain;

namespace TaskList.UnitTests;

public class TaskDueDateTests
{
    private static readonly DateOnly Today = new(2026, 1, 1);

    [Fact]
    public void Create_accepts_a_calendar_date()
    {
        var errors = TaskValidation.ValidateCreate("Buy milk", null, "2026-03-31");

        Assert.Empty(errors);
        Assert.Equal(new DateOnly(2026, 3, 31), TaskValidation.ParseDueOn("2026-03-31"));
    }

    [Fact]
    public void Create_without_a_due_date_is_valid()
    {
        Assert.Empty(TaskValidation.ValidateCreate("Buy milk", null, dueOn: null));
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("2026-13-01")]
    [InlineData("31/03/2026")]
    [InlineData("2026-3-1")]
    [InlineData("2026-03-31T00:00:00")]
    [InlineData("tomorrow")]
    [InlineData("")]
    public void Create_rejects_a_due_date_that_is_not_a_calendar_date(string dueOn)
    {
        var errors = TaskValidation.ValidateCreate("Buy milk", null, dueOn);

        Assert.Equal("Due date must be a calendar date in YYYY-MM-DD form.", Assert.Single(errors["dueOn"]));
    }

    [Fact]
    public void Update_validates_a_provided_due_date()
    {
        var valid = TaskValidation.ValidateUpdate(title: null, notes: null, anyFieldSet: true, dueOn: "2026-03-31");
        var invalid = TaskValidation.ValidateUpdate(title: null, notes: null, anyFieldSet: true, dueOn: "2026-02-30");

        Assert.Empty(valid);
        Assert.Single(invalid["dueOn"]);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public void Overdue_filter_accepts_true_false_or_nothing(string? text, bool expected)
    {
        var errors = TaskValidation.ValidateOverdueFilter(text, out var overdue);

        Assert.Empty(errors);
        Assert.Equal(expected, overdue);
    }

    [Theory]
    [InlineData("")]
    [InlineData("yes")]
    [InlineData("1")]
    public void Overdue_filter_rejects_anything_else(string text)
    {
        var errors = TaskValidation.ValidateOverdueFilter(text, out var overdue);

        Assert.False(overdue);
        Assert.Equal("Overdue must be true or false.", Assert.Single(errors["overdue"]));
    }

    [Theory]
    [InlineData("2025-12-31", TaskState.Todo, true)]
    [InlineData("2025-06-01", TaskState.Doing, true)]
    [InlineData("2025-12-31", TaskState.Done, false)]
    [InlineData("2026-01-01", TaskState.Todo, false)]
    [InlineData("2026-01-02", TaskState.Todo, false)]
    [InlineData(null, TaskState.Todo, false)]
    public void Overdue_means_due_before_today_and_not_done(string? dueOn, TaskState status, bool expected)
    {
        var task = new TaskItem
        {
            Title = "Task",
            Status = status,
            DueOn = dueOn is null ? null : DateOnly.Parse(dueOn, System.Globalization.CultureInfo.InvariantCulture),
        };

        var isOverdue = TaskQueries.Overdue(Today).Compile()(task);

        Assert.Equal(expected, isOverdue);
    }
}
