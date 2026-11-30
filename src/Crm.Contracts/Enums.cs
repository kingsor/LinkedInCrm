namespace Crm.Contracts;

// I valori numerici devono restare allineati a Crm.Domain.InteractionKind / MessageDirection.
public enum InteractionType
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

public enum InteractionDirection
{
    None = 0,
    Inbound = 1,
    Outbound = 2
}
