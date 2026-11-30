using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Crm.Contracts;
using Crm.Desktop.Services;

namespace Crm.Desktop.ViewModels;

public sealed record YearBar(int Year, int Count, double Max);

public partial class InsightsViewModel(CrmApiProvider api) : PageViewModel
{
    public ObservableCollection<YearBar> ConnectionsByYear { get; } = [];
    public ObservableCollection<DormantContactDto> Dormant { get; } = [];
    public ObservableCollection<ContactBriefDto> NeverContacted { get; } = [];
    public ObservableCollection<CompanyDto> TopCompanies { get; } = [];
    public ObservableCollection<PendingInvitationDto> PendingInvitations { get; } = [];
    public ObservableCollection<JobChangeDto> JobChanges { get; } = [];

    public IReadOnlyList<int> MonthOptions { get; } = [3, 6, 12, 24];

    [ObservableProperty] private SummaryDto? _summary;
    [ObservableProperty] private int _dormantMonths = 6;

    public override Task ActivateAsync() => RefreshAsync();

    [RelayCommand]
    private Task RefreshAsync() => RunSafeAsync(async () =>
    {
        var summary = await api.Api.GetSummaryAsync();
        Summary = summary;
        var max = summary.ConnectionsByYear.Count == 0 ? 1 : summary.ConnectionsByYear.Max(y => y.Count);
        Fill(ConnectionsByYear, summary.ConnectionsByYear.Select(y => new YearBar(y.Year, y.Count, max)));

        Fill(Dormant, await api.Api.GetDormantAsync(DormantMonths));
        Fill(NeverContacted, await api.Api.GetNeverContactedAsync());
        Fill(TopCompanies, await api.Api.GetTopCompaniesAsync());
        Fill(PendingInvitations, await api.Api.GetPendingInvitationsAsync());
        Fill(JobChanges, await api.Api.GetJobChangesAsync());
    });

    partial void OnDormantMonthsChanged(int value) =>
        _ = RunSafeAsync(async () => Fill(Dormant, await api.Api.GetDormantAsync(value)));
}
