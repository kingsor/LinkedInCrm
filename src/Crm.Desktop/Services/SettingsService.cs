using System.Text.Json;

namespace Crm.Desktop.Services;

public sealed class AppSettings
{
    public string BaseUrl { get; set; } = "http://localhost:5080";
    public string? ApiKey { get; set; }
}

/// <summary>Salva le impostazioni in %APPDATA%/LinkedInCrm/settings.json (o ~/.config su Linux/macOS).</summary>
public sealed class SettingsService
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LinkedInCrm");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public AppSettings Current { get; private set; } = Load();

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, Json));
        Current = settings;
    }

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // File corrotto: si riparte dai valori di default.
        }
        return new AppSettings();
    }
}
