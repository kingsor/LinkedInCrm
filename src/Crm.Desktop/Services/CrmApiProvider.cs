using Refit;

namespace Crm.Desktop.Services;

/// <summary>
/// Crea il client Refit a partire dalle impostazioni correnti.
/// Dopo aver cambiato URL o API key basta chiamare Rebuild().
/// </summary>
public sealed class CrmApiProvider
{
    private readonly SettingsService _settings;

    public CrmApiProvider(SettingsService settings)
    {
        _settings = settings;
        Api = Build();
    }

    public ICrmApi Api { get; private set; }

    public void Rebuild() => Api = Build();

    private ICrmApi Build()
    {
        var baseUrl = _settings.Current.BaseUrl;
        if (!Uri.TryCreate(baseUrl?.TrimEnd('/'), UriKind.Absolute, out var baseUri))
            baseUri = new Uri("http://localhost:5080");

        var http = new HttpClient(new ApiKeyHandler(_settings) { InnerHandler = new HttpClientHandler() })
        {
            BaseAddress = baseUri,
            Timeout = TimeSpan.FromMinutes(10) // gli import grandi richiedono tempo
        };

        // Refit 17: client e metadati JSON sono generati a compile time (niente reflection).
        // Le opzioni (camelCase, enum come stringhe) vengono da CrmJsonContext.
        return RestService.ForGenerated<ICrmApi>(http, CrmJsonContext.Default);
    }

    private sealed class ApiKeyHandler(SettingsService settings) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (!string.IsNullOrWhiteSpace(settings.Current.ApiKey))
                request.Headers.TryAddWithoutValidation("X-Api-Key", settings.Current.ApiKey);
            return base.SendAsync(request, ct);
        }
    }
}
