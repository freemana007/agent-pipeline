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
    public void Update_validates_a_provided_title_and_ignores_an_omitted_one()
    {
        var omitted = TaskValidation.ValidateUpdate(title: null, notes: "later", anyFieldSet: true);
        var blank = TaskValidation.ValidateUpdate(title: " ", notes: null, anyFieldSet: true);

        Assert.Empty(omitted);
        Assert.Equal("Title is required.", Assert.Single(blank["title"]));
    }
}
