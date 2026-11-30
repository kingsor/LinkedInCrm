namespace Crm.Domain;

// Valori allineati a Crm.Contracts.InteractionType / InteractionDirection.
// Nel database sono salvati come stringa, quindi l'ordine qui non impatta i dati.
public enum InteractionKind
{
    Message = 0,
    InvitationSent = 1,
    InvitationReceived = 2,
    Note = 3,
    Call = 4,
    Meeting = 5,
    Email = 6,
    JobChange = 7
}

public enum MessageDirection
{
    None = 0,
    Inbound = 1,
    Outbound = 2
}
