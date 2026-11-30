using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Crm.Desktop.ViewModels;

public sealed record NavItem(string Label, PageViewModel Page);

public partial class MainWindowViewModel : ViewModelBase
{
    public ObservableCollection<NavItem> NavItems { get; }

    [ObservableProperty] private NavItem? _selectedNav;
    [ObservableProperty] private PageViewModel? _currentPage;

    public MainWindowViewModel(
        ContactsViewModel contacts,
        CompaniesViewModel companies,
        InsightsViewModel insights,
        ImportViewModel import,
        SettingsViewModel settings)
    {
        NavItems =
        [
            new("👥  Contatti", contacts),
            new("🏢  Aziende", companies),
            new("📊  Insight", insights),
            new("⬆️  Import LinkedIn", import),
            new("⚙️  Impostazioni", settings)
        ];
        SelectedNav = NavItems[0];
    }

    partial void OnSelectedNavChanged(NavItem? value)
    {
        CurrentPage = value?.Page;
        if (value?.Page is { } page) _ = page.ActivateAsync();
    }
}
