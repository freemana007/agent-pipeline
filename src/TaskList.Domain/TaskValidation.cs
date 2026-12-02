namespace TaskList.Domain;

/// <summary>
/// Rules for task titles and notes. Titles are trimmed before they are validated and stored. Notes are kept as sent.
/// </summary>
public static class TaskValidation
{
    public const int MaxTitleLength = 120;

    public const int MaxNotesLength = 2000;

    private static readonly Dictionary<string, TaskState> StatusFilters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["todo"] = TaskState.Todo,
        ["doing"] = TaskState.Doing,
        ["done"] = TaskState.Done,
    };

    /// <summary>
    /// Removes leading and trailing whitespace from a title. Internal spacing is kept. Null stays null.
    /// </summary>
    public static string? NormalizeTitle(string? title) => title?.Trim();

    public static Dictionary<string, string[]> ValidateCreate(string? title, string? notes, string? dueOn = null)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        ValidateTitle(title, errors);
        ValidateNotes(notes, errors);
        return Freeze(errors);
    }

    // STUB for the failing-tests commit. Replaced by the real rules in the next commit.
    public static DateOnly ParseDueOn(string dueOn) => default;

    // STUB for the failing-tests commit.
    public static Dictionary<string, string[]> ValidateOverdueFilter(string? overdue, out bool value)
    {
        value = false;
        return new Dictionary<string, string[]>(StringComparer.Ordinal);
    }

    /// <summary>
    /// A null query means "no filter". Any other value must be todo, doing, or done, ignoring case.
    /// </summary>
    public static Dictionary<string, string[]> ValidateStatusFilter(string? status, out TaskState? value)
    {
        value = null;
        if (status is null)
        {
            return new Dictionary<string, string[]>(StringComparer.Ordinal);
        }

        if (StatusFilters.TryGetValue(status, out var parsed))
        {
            value = parsed;
            return new Dictionary<string, string[]>(StringComparer.Ordinal);
        }

        return new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["status"] = ["Status must be todo, doing, or done."],
        };
    }

    public static Dictionary<string, string[]> ValidateUpdate(string? title, string? notes, bool anyFieldSet, string? dueOn = null)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (!anyFieldSet)
        {
            Add(errors, "body", "At least one of title, notes, or status is required.");
        }

        if (title is not null)
        {
            ValidateTitle(title, errors);
        }

        if (notes is not null)
        {
            ValidateNotes(notes, errors);
        }

        return Freeze(errors);
    }

    private static void ValidateTitle(string? title, Dictionary<string, List<string>> errors)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            Add(errors, "title", "Title is required.");
            return;
        }

        if (title.Trim().Length > MaxTitleLength)
        {
            Add(errors, "title", $"Title must be {MaxTitleLength} characters or fewer.");
        }
    }

    private static void ValidateNotes(string? notes, Dictionary<string, List<string>> errors)
    {
        if (notes is not null && notes.Length > MaxNotesLength)
        {
            Add(errors, "notes", $"Notes must be {MaxNotesLength} characters or fewer.");
        }
    }

    private static void Add(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors[key] = messages;
        }

        messages.Add(message);
    }

    private static Dictionary<string, string[]> Freeze(Dictionary<string, List<string>> errors)
    {
        return errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal);
    }
}
