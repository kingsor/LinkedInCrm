using System.Collections.ObjectModel;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Crm.Contracts;
using Crm.Desktop.Services;
using Refit;

namespace Crm.Desktop.ViewModels;

public partial class ImportViewModel(CrmApiProvider api, PlatformService platform) : PageViewModel
{
    public ObservableCollection<string> ResultLines { get; } = [];
    public ObservableCollection<ImportRunDto> Runs { get; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(SelectedFileName))]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    private IStorageFile? _selectedFile;

    public string SelectedFileName => SelectedFile?.Name ?? "Nessun file selezionato";

    public override Task ActivateAsync() => LoadRunsAsync();

    private Task LoadRunsAsync() => RunSafeAsync(async () => Fill(Runs, await api.Api.GetImportRunsAsync()));

    [RelayCommand]
    private async Task SelectFileAsync()
    {
        var file = await platform.PickImportFileAsync();
        if (file is not null) SelectedFile = file;
    }

    private bool CanImport() => SelectedFile is not null;

    [RelayCommand(CanExecute = nameof(CanImport))]
    private Task ImportAsync() => RunSafeAsync(async () =>
    {
        if (SelectedFile is not { } file) return;

        ResultLines.Clear();
        StatusMessage = "Import in corso…";

        await using var stream = await file.OpenReadAsync();
        var contentType = file.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? "application/zip" : "text/csv";
        var r = await api.Api.ImportLinkedInAsync(new StreamPart(stream, file.Name, contentType));

        ResultLines.Add($"File elaborati: {string.Join(", ", r.FilesProcessed)}");
        ResultLines.Add($"Righe lette: {r.ConnectionsRead} collegamenti, {r.MessagesRead} messaggi, {r.InvitationsRead} inviti");
        ResultLines.Add($"Contatti: {r.ContactsCreated} nuovi, {r.ContactsUpdated} aggiornati");
        ResultLines.Add($"Aziende nuove: {r.CompaniesCreated}");
        ResultLines.Add($"Interazioni: {r.InteractionsCreated} nuove, {r.InteractionsSkipped} già presenti");
        ResultLines.Add($"Cambi di azienda rilevati: {r.JobChangesDetected}");
        ResultLines.Add($"Profilo proprietario: {r.OwnerProfileKey ?? "non determinato"}");
        foreach (var w in r.Warnings) ResultLines.Add($"⚠ {w}");

        StatusMessage = $"Import completato in {r.DurationSeconds:0.##} s";
        Fill(Runs, await api.Api.GetImportRunsAsync());
    });
}
