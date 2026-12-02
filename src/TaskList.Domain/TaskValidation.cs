using System.Globalization;

namespace TaskList.Domain;

/// <summary>
/// Rules for task titles, notes, due dates, and list queries. Titles are trimmed before they are validated and stored. Notes are kept as sent.
/// </summary>
public static class TaskValidation
{
    public const int MaxTitleLength = 120;

    public const int MaxNotesLength = 2000;

    private const string DueOnFormat = "yyyy-MM-dd";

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
        ValidateDueOn(dueOn, errors);
        return Freeze(errors);
    }

    /// <summary>
    /// Parses a due date that has already passed validation. The only accepted form is YYYY-MM-DD.
    /// </summary>
    public static DateOnly ParseDueOn(string dueOn)
    {
        return DateOnly.ParseExact(dueOn, DueOnFormat, CultureInfo.InvariantCulture, DateTimeStyles.None);
    }

    /// <summary>
    /// A null query or "false" means "no overdue filter". "true" means overdue tasks only. Case is ignored.
    /// </summary>
    public static Dictionary<string, string[]> ValidateOverdueFilter(string? overdue, out bool value)
    {
        value = false;
        if (overdue is null || string.Equals(overdue, "false", StringComparison.OrdinalIgnoreCase))
        {
            return new Dictionary<string, string[]>(StringComparer.Ordinal);
        }

        if (string.Equals(overdue, "true", StringComparison.OrdinalIgnoreCase))
        {
            value = true;
            return new Dictionary<string, string[]>(StringComparer.Ordinal);
        }

        return new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["overdue"] = ["Overdue must be true or false."],
        };
    }

    /// <summary>
    /// Validates both list query parameters and reports every problem in one response.
    /// </summary>
    public static Dictionary<string, string[]> ValidateListQuery(
        string? status,
        string? overdue,
        out TaskState? statusFilter,
        out bool overdueOnly)
    {
        var errors = ValidateStatusFilter(status, out statusFilter);
        foreach (var pair in ValidateOverdueFilter(overdue, out overdueOnly))
        {
            errors[pair.Key] = pair.Value;
        }

        return errors;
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

        ValidateDueOn(dueOn, errors);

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

    private static void ValidateDueOn(string? dueOn, Dictionary<string, List<string>> errors)
    {
        if (dueOn is not null
            && !DateOnly.TryParseExact(dueOn, DueOnFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            Add(errors, "dueOn", "Due date must be a calendar date in YYYY-MM-DD form.");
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
