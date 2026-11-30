namespace Crm.Contracts;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

// ---------- Contatti ----------

public sealed record ContactListItemDto(
    Guid Id,
    string FullName,
    string? CompanyName,
    string? Position,
    string? Email,
    string? LinkedInUrl,
    bool IsConnection,
    DateOnly? ConnectedOn,
    DateTimeOffset? LastInteractionAt,
    int InteractionCount,
    IReadOnlyList<string> Tags);

public sealed record InteractionStatsDto(
    int Messages,
    int Inbound,
    int Outbound,
    DateTimeOffset? FirstInteractionAt,
    DateTimeOffset? LastInteractionAt);

public sealed record ContactDetailDto(
    Guid Id,
    string FirstName,
    string LastName,
    string FullName,
    string? Email,
    string? Position,
    Guid? CompanyId,
    string? CompanyName,
    string? LinkedInUrl,
    bool IsConnection,
    DateOnly? ConnectedOn,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<TagDto> Tags,
    InteractionStatsDto Stats);

public sealed record ContactUpsertDto(
    string FirstName,
    string LastName,
    string? Email,
    string? Position,
    string? CompanyName,
    string? LinkedInUrl,
    string? Notes);

// ---------- Interazioni ----------

public sealed record InteractionDto(
    Guid Id,
    InteractionType Type,
    InteractionDirection Direction,
    DateTimeOffset OccurredAt,
    string? Subject,
    string? Content);

public sealed record CreateInteractionDto(
    InteractionType Type,
    InteractionDirection Direction,
    DateTimeOffset? OccurredAt,
    string? Subject,
    string? Content);

// ---------- Tag e aziende ----------

public sealed record TagDto(Guid Id, string Name, string? Color, int ContactCount);

public sealed record TagCreateDto(string Name, string? Color);

public sealed record CompanyDto(Guid Id, string Name, int ContactCount, DateTimeOffset? LastInteractionAt);

// ---------- Import ----------

public sealed record ImportResultDto(
    string Source,
    IReadOnlyList<string> FilesProcessed,
    int ConnectionsRead,
    int MessagesRead,
    int InvitationsRead,
    int ContactsCreated,
    int ContactsUpdated,
    int CompaniesCreated,
    int InteractionsCreated,
    int InteractionsSkipped,
    int JobChangesDetected,
    string? OwnerProfileKey,
    IReadOnlyList<string> Warnings,
    double DurationSeconds);

public sealed record ImportRunDto(
    Guid Id,
    DateTimeOffset StartedAt,
    string Source,
    int ContactsCreated,
    int ContactsUpdated,
    int InteractionsCreated);

// ---------- Insight ----------

public sealed record YearCountDto(int Year, int Count);

public sealed record SummaryDto(
    int Contacts,
    int Connections,
    int Companies,
    int Messages,
    int InteractionsLast30Days,
    int PendingInvitations,
    IReadOnlyList<YearCountDto> ConnectionsByYear);

public sealed record DormantContactDto(
    Guid ContactId,
    string FullName,
    string? CompanyName,
    string? Position,
    DateTimeOffset LastMessageAt,
    int MessageCount);

public sealed record ContactBriefDto(
    Guid ContactId,
    string FullName,
    string? CompanyName,
    string? Position,
    DateOnly? ConnectedOn);

public sealed record PendingInvitationDto(Guid ContactId, string FullName, DateTimeOffset SentAt, string? Message);

public sealed record JobChangeDto(Guid ContactId, string FullName, DateTimeOffset DetectedAt, string? Description);

public sealed record HealthDto(string Status, bool Database, string Version);
