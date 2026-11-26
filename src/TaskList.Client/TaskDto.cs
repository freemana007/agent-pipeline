namespace TaskList.Client;

public sealed record TaskDto(
    Guid Id,
    string Title,
    string Notes,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
