using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Crm.Contracts;
using Crm.Desktop.Services;

namespace Crm.Desktop.ViewModels;

public partial class TagSelection(TagDto tag, bool isSelected) : ObservableObject
{
    public TagDto Tag { get; } = tag;
    [ObservableProperty] private bool _isSelected = isSelected;
}

public partial class ContactsViewModel(CrmApiProvider api, PlatformService platform) : PageViewModel
{
    private const int PageSize = 50;
    private CancellationTokenSource? _searchDebounce;
    private bool _tagsLoaded;

    public ObservableCollection<ContactListItemDto> Contacts { get; } = [];
    public ObservableCollection<TagDto> AllTags { get; } = [];
    public ObservableCollection<TagSelection> TagSelections { get; } = [];
    public ObservableCollection<InteractionDto> Interactions { get; } = [];

    public IReadOnlyList<string> SortOptions { get; } =
        ["Nome", "Ultima interazione", "Data collegamento", "Azienda"];

    public IReadOnlyList<InteractionType> ManualInteractionTypes { get; } =
        [InteractionType.Note, InteractionType.Call, InteractionType.Meeting, InteractionType.Email];

    // ---- filtri e paginazione ----
    [ObservableProperty] private string? _searchText;
    [ObservableProperty] private TagDto? _filterTag;
    [ObservableProperty] private int _sortIndex;
    [ObservableProperty] private bool _onlyConnections;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PageInfo))] private int _page = 1;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PageInfo))] private int _totalPages;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PageInfo))] private int _totalCount;

    public string PageInfo => $"Pagina {Page} di {Math.Max(TotalPages, 1)} · {TotalCount} contatti";

    // ---- dettaglio ----
    [ObservableProperty] private ContactListItemDto? _selectedContact;
    [ObservableProperty] private ContactDetailDto? _detail;
    [ObservableProperty] private string? _editEmail;
    [ObservableProperty] private string? _editPosition;
    [ObservableProperty] private string? _editCompany;
    [ObservableProperty] private string? _editNotes;
    [ObservableProperty] private string? _newTagName;
    [ObservableProperty] private InteractionType _newInteractionType = InteractionType.Note;
    [ObservableProperty] private string? _newInteractionText;

    public override async Task ActivateAsync()
    {
        if (!_tagsLoaded)
        {
            await RunSafeAsync(async () => Fill(AllTags, await api.Api.GetTagsAsync()));
            _tagsLoaded = ErrorMessage is null;
        }
        await LoadAsync();
    }

    // ---- lista ----

    [RelayCommand]
    private Task LoadAsync() => RunSafeAsync(async () =>
    {
        var sort = SortIndex switch
        {
            1 => "lastInteraction",
            2 => "connectedOn",
            3 => "company",
            _ => "name"
        };
        var result = await api.Api.GetContactsAsync(
            SearchText, FilterTag?.Id, null, OnlyConnections ? true : (bool?)null, sort, Page, PageSize);

        Fill(Contacts, result.Items);
        TotalPages = result.TotalPages;
        TotalCount = result.TotalCount;
    });

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (Page >= TotalPages) return;
        Page++;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task PreviousPageAsync()
    {
        if (Page <= 1) return;
        Page--;
        await LoadAsync();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        SearchText = null;
        FilterTag = null;
        OnlyConnections = false;
    }

    partial void OnSearchTextChanged(string? value) => DebouncedReload();
    partial void OnFilterTagChanged(TagDto? value) => ReloadFromFirstPage();
    partial void OnSortIndexChanged(int value) => ReloadFromFirstPage();
    partial void OnOnlyConnectionsChanged(bool value) => ReloadFromFirstPage();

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
        ReloadFromFirstPage();
    }

    private void ReloadFromFirstPage()
    {
        Page = 1;
        _ = LoadAsync();
    }

    // ---- dettaglio ----

    partial void OnSelectedContactChanged(ContactListItemDto? value) => _ = LoadDetailAsync(value?.Id);

    private Task LoadDetailAsync(Guid? id) => RunSafeAsync(async () =>
    {
        Interactions.Clear();
        TagSelections.Clear();
        if (id is null)
        {
            Detail = null;
            return;
        }

        var detail = await api.Api.GetContactAsync(id.Value);
        var interactions = await api.Api.GetInteractionsAsync(id.Value);

        Detail = detail;
        EditEmail = detail.Email;
        EditPosition = detail.Position;
        EditCompany = detail.CompanyName;
        EditNotes = detail.Notes;

        Fill(Interactions, interactions);
        var selected = detail.Tags.Select(t => t.Id).ToHashSet();
        Fill(TagSelections, AllTags.Select(t => new TagSelection(t, selected.Contains(t.Id))));
    });

    [RelayCommand]
    private Task SaveContactAsync() => RunSafeAsync(async () =>
    {
        if (Detail is not { } d) return;
        var dto = new ContactUpsertDto(d.FirstName, d.LastName, EditEmail, EditPosition, EditCompany, d.LinkedInUrl, EditNotes);
        Detail = await api.Api.UpdateContactAsync(d.Id, dto);
        StatusMessage = "Contatto salvato";
    });

    [RelayCommand]
    private async Task OpenLinkedInAsync()
    {
        if (Detail?.LinkedInUrl is { } url) await platform.OpenUrlAsync(url);
    }

    [RelayCommand]
    private Task CreateTagAsync() => RunSafeAsync(async () =>
    {
        var name = NewTagName?.Trim();
        if (string.IsNullOrEmpty(name)) return;

        var tag = await api.Api.CreateTagAsync(new TagCreateDto(name, null));
        AllTags.Add(tag);
        if (Detail is not null) TagSelections.Add(new TagSelection(tag, true));
        NewTagName = null;
    });

    [RelayCommand]
    private Task SaveTagsAsync() => RunSafeAsync(async () =>
    {
        if (Detail is not { } d) return;
        var ids = TagSelections.Where(t => t.IsSelected).Select(t => t.Tag.Id).ToList();
        await api.Api.SetContactTagsAsync(d.Id, ids);
        StatusMessage = "Tag aggiornati";
    });

    [RelayCommand]
    private Task AddInteractionAsync() => RunSafeAsync(async () =>
    {
        if (Detail is not { } d || string.IsNullOrWhiteSpace(NewInteractionText)) return;

        var created = await api.Api.AddInteractionAsync(d.Id, new CreateInteractionDto(
            NewInteractionType, InteractionDirection.None, DateTimeOffset.UtcNow, null, NewInteractionText.Trim()));

        Interactions.Insert(0, created);
        NewInteractionText = null;
    });
}
