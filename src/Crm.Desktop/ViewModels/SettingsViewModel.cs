using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Crm.Desktop.Services;

namespace Crm.Desktop.ViewModels;

public partial class SettingsViewModel : PageViewModel
{
    private readonly SettingsService _settings;
    private readonly CrmApiProvider _api;

    [ObservableProperty] private string _baseUrl;
    [ObservableProperty] private string? _apiKey;

    public SettingsViewModel(SettingsService settings, CrmApiProvider api)
    {
        _settings = settings;
        _api = api;
        _baseUrl = settings.Current.BaseUrl;
        _apiKey = settings.Current.ApiKey;
    }

    [RelayCommand]
    private void Save()
    {
        ErrorMessage = null;
        if (!Uri.TryCreate(BaseUrl?.Trim(), UriKind.Absolute, out _))
        {
            ErrorMessage = "URL non valido (es. http://localhost:5080)";
            return;
        }

        _settings.Save(new AppSettings { BaseUrl = BaseUrl!.Trim(), ApiKey = ApiKey?.Trim() });
        _api.Rebuild();
        StatusMessage = "Impostazioni salvate";
    }

    [RelayCommand]
    private Task TestConnectionAsync() => RunSafeAsync(async () =>
    {
        Save();
        if (ErrorMessage is not null) return;
        var health = await _api.Api.HealthAsync();
        StatusMessage = health.Database
            ? $"Connessione OK · API v{health.Version} · database raggiungibile"
            : "API raggiungibile ma il database non risponde";
    });
}
