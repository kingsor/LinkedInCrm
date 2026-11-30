using Crm.Contracts;
using Crm.Domain;

namespace Crm.Api.Endpoints;

internal static class Mapping
{
    public static InteractionDto ToDto(this Interaction i) => new(
        i.Id,
        (InteractionType)(int)i.Kind,
        (InteractionDirection)(int)i.Direction,
        i.OccurredAt,
        i.Subject,
        i.Content);

    public static InteractionKind ToDomain(this InteractionType t) => (InteractionKind)(int)t;
    public static MessageDirection ToDomain(this InteractionDirection d) => (MessageDirection)(int)d;

    public static string? Clean(this string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
