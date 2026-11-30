using System.Globalization;
using Avalonia.Data.Converters;
using Crm.Contracts;

namespace Crm.Desktop.Converters;

/// <summary>Mostra le date UTC dell'API nell'ora locale.</summary>
public sealed class LocalTimeConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        DateTimeOffset d => d.ToLocalTime().ToString(parameter as string ?? "dd/MM/yyyy HH:mm", culture),
        DateOnly d => d.ToString("dd/MM/yyyy", culture),
        DateTime d => d.ToLocalTime().ToString(parameter as string ?? "dd/MM/yyyy HH:mm", culture),
        _ => null
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class EnumLabelConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        InteractionType.Message => "Messaggio",
        InteractionType.InvitationSent => "Invito inviato",
        InteractionType.InvitationReceived => "Invito ricevuto",
        InteractionType.Note => "Nota",
        InteractionType.Call => "Chiamata",
        InteractionType.Meeting => "Incontro",
        InteractionType.Email => "Email",
        InteractionType.JobChange => "Cambio lavoro",
        InteractionDirection.Inbound => "↓ ricevuto",
        InteractionDirection.Outbound => "↑ inviato",
        InteractionDirection.None => "",
        _ => value?.ToString()
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
