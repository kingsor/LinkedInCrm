using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Crm.Contracts;
using Crm.Desktop.Services;

namespace Crm.Desktop.ViewModels;

public partial class CompaniesViewModel(CrmApiProvider api) : PageViewModel
{
    private CancellationTokenSource? _searchDebounce;

    public ObservableCollection<CompanyDto> Companies { get; } = [];
    public ObservableCollection<ContactListItemDto> CompanyContacts { get; } = [];

    [ObservableProperty] private string? _searchText;
    [ObservableProperty] private CompanyDto? _selectedCompany;
    [ObservableProperty] private int _totalCount;

    public override Task ActivateAsync() => LoadAsync();

    [RelayCommand]
    private Task LoadAsync() => RunSafeAsync(async () =>
    {
        var result = await api.Api.GetCompaniesAsync(SearchText, 1, 500);
        Fill(Companies, result.Items);
        TotalCount = result.TotalCount;
    });

    partial void OnSearchTextChanged(string? value) => DebouncedReload();

    private async void DebouncedReload()
    {
        _searchDebounce?.Cancel();
        var cts = _searchDebounce = new CancellationTokenSource();
        try
        {
            await Task.Delay(350, cts.Token);
        }
        catch (TaskCanceledException)
        {
            return;
        }
        await LoadAsync();
    }

    partial void OnSelectedCompanyChanged(CompanyDto? value) => _ = RunSafeAsync(async () =>
    {
        CompanyContacts.Clear();
        if (value is null) return;
        var result = await api.Api.GetContactsAsync(null, null, value.Id, null, "lastInteraction", 1, 500);
        Fill(CompanyContacts, result.Items);
    });
}
