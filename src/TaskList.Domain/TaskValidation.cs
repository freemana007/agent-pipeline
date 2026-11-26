namespace TaskList.Domain;

/// <summary>
/// Rules for task titles and notes. Titles are not trimmed: surrounding whitespace is stored as sent.
/// </summary>
public static class TaskValidation
{
    public const int MaxTitleLength = 120;

    public const int MaxNotesLength = 2000;

    public static Dictionary<string, string[]> ValidateCreate(string? title, string? notes)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        ValidateTitle(title, errors);
        ValidateNotes(notes, errors);
        return Freeze(errors);
    }

    public static Dictionary<string, string[]> ValidateUpdate(string? title, string? notes, bool anyFieldSet)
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

        if (title.Length > MaxTitleLength)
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
