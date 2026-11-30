using Crm.Contracts;
using Refit;

namespace Crm.Desktop.Services;

/// <summary>Client REST generato da Refit; riusa i DTO di Crm.Contracts.</summary>
public interface ICrmApi
{
    [Get("/health")]
    Task<HealthDto> HealthAsync(CancellationToken ct = default);

    // ---- Contatti ----
    [Get("/api/contacts")]
    Task<PagedResult<ContactListItemDto>> GetContactsAsync(
        string? search, Guid? tagId, Guid? companyId, bool? isConnection, string? sort,
        int page = 1, int pageSize = 50, CancellationToken ct = default);

    [Get("/api/contacts/{id}")]
    Task<ContactDetailDto> GetContactAsync(Guid id, CancellationToken ct = default);

    [Post("/api/contacts")]
    Task<ContactDetailDto> CreateContactAsync([Body] ContactUpsertDto dto, CancellationToken ct = default);

    [Put("/api/contacts/{id}")]
    Task<ContactDetailDto> UpdateContactAsync(Guid id, [Body] ContactUpsertDto dto, CancellationToken ct = default);

    [Delete("/api/contacts/{id}")]
    Task DeleteContactAsync(Guid id, CancellationToken ct = default);

    [Get("/api/contacts/{id}/interactions")]
    Task<List<InteractionDto>> GetInteractionsAsync(Guid id, int take = 200, CancellationToken ct = default);

    [Post("/api/contacts/{id}/interactions")]
    Task<InteractionDto> AddInteractionAsync(Guid id, [Body] CreateInteractionDto dto, CancellationToken ct = default);

    [Put("/api/contacts/{id}/tags")]
    Task SetContactTagsAsync(Guid id, [Body] List<Guid> tagIds, CancellationToken ct = default);

    // ---- Tag e aziende ----
    [Get("/api/tags")]
    Task<List<TagDto>> GetTagsAsync(CancellationToken ct = default);

    [Post("/api/tags")]
    Task<TagDto> CreateTagAsync([Body] TagCreateDto dto, CancellationToken ct = default);

    [Delete("/api/tags/{id}")]
    Task DeleteTagAsync(Guid id, CancellationToken ct = default);

    [Get("/api/companies")]
    Task<PagedResult<CompanyDto>> GetCompaniesAsync(string? search, int page = 1, int pageSize = 50, CancellationToken ct = default);

    // ---- Import ----
    [Multipart]
    [Post("/api/import/linkedin")]
    Task<ImportResultDto> ImportLinkedInAsync([AliasAs("file")] StreamPart file, CancellationToken ct = default);

    [Get("/api/import/runs")]
    Task<List<ImportRunDto>> GetImportRunsAsync(CancellationToken ct = default);

    // ---- Insight ----
    [Get("/api/insights/summary")]
    Task<SummaryDto> GetSummaryAsync(CancellationToken ct = default);

    [Get("/api/insights/dormant")]
    Task<List<DormantContactDto>> GetDormantAsync(int months = 6, int limit = 200, CancellationToken ct = default);

    [Get("/api/insights/never-contacted")]
    Task<List<ContactBriefDto>> GetNeverContactedAsync(int limit = 200, CancellationToken ct = default);

    [Get("/api/insights/top-companies")]
    Task<List<CompanyDto>> GetTopCompaniesAsync(int limit = 25, CancellationToken ct = default);

    [Get("/api/insights/pending-invitations")]
    Task<List<PendingInvitationDto>> GetPendingInvitationsAsync(CancellationToken ct = default);

    [Get("/api/insights/job-changes")]
    Task<List<JobChangeDto>> GetJobChangesAsync(int days = 365, CancellationToken ct = default);
}
