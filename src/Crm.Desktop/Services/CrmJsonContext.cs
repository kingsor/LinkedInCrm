using System.Text.Json;
using System.Text.Json.Serialization;
using Crm.Contracts;

namespace Crm.Desktop.Services;

/// <summary>
/// Metadati JSON generati a compile time per i tipi scambiati con l'API.
/// Refit 17 non usa la serializzazione via reflection (richiederebbe il pacchetto Refit.Reflection):
/// ogni tipo di ritorno o [Body] di <see cref="ICrmApi"/> deve comparire qui, altrimenti la chiamata
/// fallisce con un'ApiException anche se l'API risponde 200.
/// I tipi annidati (es. InteractionStatsDto, YearCountDto) sono inclusi automaticamente.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
// Risposte
[JsonSerializable(typeof(HealthDto))]
[JsonSerializable(typeof(PagedResult<ContactListItemDto>))]
[JsonSerializable(typeof(ContactDetailDto))]
[JsonSerializable(typeof(List<InteractionDto>))]
[JsonSerializable(typeof(InteractionDto))]
[JsonSerializable(typeof(List<TagDto>))]
[JsonSerializable(typeof(TagDto))]
[JsonSerializable(typeof(PagedResult<CompanyDto>))]
[JsonSerializable(typeof(List<CompanyDto>))]
[JsonSerializable(typeof(ImportResultDto))]
[JsonSerializable(typeof(List<ImportRunDto>))]
[JsonSerializable(typeof(SummaryDto))]
[JsonSerializable(typeof(List<DormantContactDto>))]
[JsonSerializable(typeof(List<ContactBriefDto>))]
[JsonSerializable(typeof(List<PendingInvitationDto>))]
[JsonSerializable(typeof(List<JobChangeDto>))]
// Body delle richieste
[JsonSerializable(typeof(ContactUpsertDto))]
[JsonSerializable(typeof(CreateInteractionDto))]
[JsonSerializable(typeof(TagCreateDto))]
[JsonSerializable(typeof(List<Guid>))]
internal sealed partial class CrmJsonContext : JsonSerializerContext;
