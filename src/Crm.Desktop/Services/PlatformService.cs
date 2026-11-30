using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace Crm.Desktop.Services;

/// <summary>Accesso a file picker e browser senza far dipendere i ViewModel dalle View.</summary>
public sealed class PlatformService
{
    private static TopLevel? Top =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public async Task<IStorageFile?> PickImportFileAsync()
    {
        if (Top is not { } top) return null;

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Seleziona l'export di LinkedIn",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Export LinkedIn (ZIP o CSV)") { Patterns = ["*.zip", "*.csv"] }
            ]
        });

        return files.Count > 0 ? files[0] : null;
    }

    public async Task OpenUrlAsync(string url)
    {
        if (Top is { } top && Uri.TryCreate(url, UriKind.Absolute, out var uri))
            await top.Launcher.LaunchUriAsync(uri);
    }
}
