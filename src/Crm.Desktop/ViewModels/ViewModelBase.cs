using System.Collections.ObjectModel;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using Refit;

namespace Crm.Desktop.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _statusMessage;

    /// <summary>Esegue una chiamata all'API mostrando stato di caricamento ed errori leggibili.</summary>
    protected async Task RunSafeAsync(Func<Task> action)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await action();
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            ErrorMessage = "API key mancante o non valida: controlla le Impostazioni.";
        }
        catch (ApiException ex)
        {
            var detail = string.IsNullOrWhiteSpace(ex.Content) ? ex.ReasonPhrase : ex.Content;
            ErrorMessage = $"Errore API {(int)ex.StatusCode}: {detail}";
        }
        catch (HttpRequestException ex)
        {
            ErrorMessage = $"Impossibile contattare l'API ({ex.Message}). Verifica che sia avviata e l'URL nelle Impostazioni.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "Richiesta scaduta o annullata.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    protected static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items) target.Add(item);
    }
}

/// <summary>Pagina selezionabile dal menu laterale.</summary>
public abstract partial class PageViewModel : ViewModelBase
{
    /// <summary>Chiamato ogni volta che la pagina viene mostrata.</summary>
    public virtual Task ActivateAsync() => Task.CompletedTask;
}
