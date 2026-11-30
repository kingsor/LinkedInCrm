namespace Crm.Domain;

public class Contact
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>URL del profilo normalizzato (per aprirlo nel browser).</summary>
    public string? LinkedInUrl { get; set; }

    /// <summary>URL normalizzato in minuscolo: chiave unica per deduplicare gli import.</summary>
    public string? LinkedInKey { get; set; }

    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Email { get; set; }
    public string? Position { get; set; }

    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }

    /// <summary>True se compare in Connections.csv (collegamento di 1° grado).</summary>
    public bool IsConnection { get; set; }
    public DateOnly? ConnectedOn { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<Interaction> Interactions { get; set; } = [];
    public List<Tag> Tags { get; set; } = [];
}

public class Company
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";

    /// <summary>Nome normalizzato (minuscolo, senza forma societaria) per raggruppare varianti.</summary>
    public string NormalizedName { get; set; } = "";

    public List<Contact> Contacts { get; set; } = [];
}

public class Interaction
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ContactId { get; set; }
    public Contact Contact { get; set; } = null!;

    public InteractionKind Kind { get; set; }
    public MessageDirection Direction { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    public string? Subject { get; set; }
    public string? Content { get; set; }
    public string? ConversationId { get; set; }

    /// <summary>Hash stabile per evitare duplicati quando si reimporta lo stesso export.</summary>
    public string? ExternalId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Tag
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
    public string? Color { get; set; }
    public List<Contact> Contacts { get; set; } = [];
}

public class ImportRun
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; set; }
    public string Source { get; set; } = "";
    public int ContactsCreated { get; set; }
    public int ContactsUpdated { get; set; }
    public int InteractionsCreated { get; set; }
}
