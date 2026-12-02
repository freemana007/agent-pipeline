using TaskList.Domain;

namespace TaskList.UnitTests;

public class TaskValidationTests
{
    [Fact]
    public void Create_accepts_a_normal_title_and_empty_notes()
    {
        var errors = TaskValidation.ValidateCreate("Buy milk", null);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_rejects_a_blank_title(string? title)
    {
        var errors = TaskValidation.ValidateCreate(title, null);

        Assert.Equal("Title is required.", Assert.Single(errors["title"]));
    }

    [Fact]
    public void Create_rejects_a_title_that_is_too_long()
    {
        var title = new string('a', TaskValidation.MaxTitleLength + 1);

        var errors = TaskValidation.ValidateCreate(title, null);

        Assert.Contains("120", Assert.Single(errors["title"]), StringComparison.Ordinal);
    }

    [Fact]
    public void Create_does_not_treat_surrounding_whitespace_as_invalid()
    {
        var errors = TaskValidation.ValidateCreate("  Buy milk  ", null);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("  Buy milk  ", "Buy milk")]
    [InlineData("\tBuy milk\n", "Buy milk")]
    [InlineData("Buy  milk", "Buy  milk")]
    [InlineData(null, null)]
    public void Normalize_title_trims_only_the_ends(string? title, string? expected)
    {
        Assert.Equal(expected, TaskValidation.NormalizeTitle(title));
    }

    [Fact]
    public void Create_measures_the_length_limit_after_trimming()
    {
        var atLimit = "  " + new string('a', TaskValidation.MaxTitleLength) + "  ";
        var overLimit = "  " + new string('a', TaskValidation.MaxTitleLength + 1) + "  ";

        Assert.Empty(TaskValidation.ValidateCreate(atLimit, null));
        Assert.Contains("120", Assert.Single(TaskValidation.ValidateCreate(overLimit, null)["title"]), StringComparison.Ordinal);
    }

    [Fact]
    public void Update_measures_the_length_limit_after_trimming()
    {
        var atLimit = " " + new string('a', TaskValidation.MaxTitleLength) + " ";

        Assert.Empty(TaskValidation.ValidateUpdate(atLimit, notes: null, anyFieldSet: true));
    }

    [Fact]
    public void Create_rejects_notes_that_are_too_long()
    {
        var notes = new string('n', TaskValidation.MaxNotesLength + 1);

        var errors = TaskValidation.ValidateCreate("Buy milk", notes);

        Assert.Contains("2000", Assert.Single(errors["notes"]), StringComparison.Ordinal);
    }

    [Fact]
    public void Update_requires_at_least_one_field()
    {
        var errors = TaskValidation.ValidateUpdate(title: null, notes: null, anyFieldSet: false);

        Assert.Equal("At least one of title, notes, or status is required.", Assert.Single(errors["body"]));
    }

    [Fact]
    public void Status_filter_is_absent_when_the_query_is_omitted()
    {
        var errors = TaskValidation.ValidateStatusFilter(null, out var status);

        Assert.Empty(errors);
        Assert.Null(status);
    }

    [Theory]
    [InlineData("todo", TaskState.Todo)]
    [InlineData("doing", TaskState.Doing)]
    [InlineData("done", TaskState.Done)]
    [InlineData("DONE", TaskState.Done)]
    public void Status_filter_accepts_the_three_status_names(string text, TaskState expected)
    {
        var errors = TaskValidation.ValidateStatusFilter(text, out var status);

        Assert.Empty(errors);
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("later")]
    [InlineData("1")]
    public void Status_filter_rejects_anything_else(string text)
    {
        var errors = TaskValidation.ValidateStatusFilter(text, out var status);

        Assert.Null(status);
        Assert.Equal("Status must be todo, doing, or done.", Assert.Single(errors["status"]));
    }

    [Fact]
    public void Update_validates_a_provided_title_and_ignores_an_omitted_one()
    {
        var omitted = TaskValidation.ValidateUpdate(title: null, notes: "later", anyFieldSet: true);
        var blank = TaskValidation.ValidateUpdate(title: " ", notes: null, anyFieldSet: true);

        Assert.Empty(omitted);
        Assert.Equal("Title is required.", Assert.Single(blank["title"]));
    }
}
