using System.Globalization;
using CsvHelper;

namespace Crm.Infrastructure.Import;

public sealed record LinkedInConnection(
    string FirstName, string LastName, string? Url, string? Email,
    string? Company, string? Position, DateOnly? ConnectedOn);

public sealed record LinkedInMessage(
    string? ConversationId, string? ConversationTitle, string? FromName, string? SenderUrl,
    string? ToNames, IReadOnlyList<string> RecipientUrls, DateTimeOffset? Date,
    string? Subject, string? Content, string? Folder);

public sealed record LinkedInInvitation(
    string? FromName, string? ToName, DateTimeOffset? SentAt, string? Message,
    string? Direction, string? InviterUrl, string? InviteeUrl);

/// <summary>
/// Parser tolleranti: cercano le colonne per nome (anche con varianti),
/// ignorano colonne mancanti e righe malformate.
/// </summary>
public static class LinkedInCsvParser
{
    public static List<LinkedInConnection> ParseConnections(string text, List<string> warnings)
    {
        var list = new List<LinkedInConnection>();
        using var csv = Open(SkipToHeader(text, "First Name"));
        while (csv.Read())
        {
            var first = Get(csv, "First Name") ?? "";
            var last = Get(csv, "Last Name") ?? "";
            var url = Get(csv, "URL", "Profile URL");
            if (first.Length == 0 && last.Length == 0 && url is null) continue;

            var connectedRaw = Get(csv, "Connected On");
            var connectedOn = DateParsing.ParseDate(connectedRaw);
            if (connectedRaw is not null && connectedOn is null)
                warnings.Add($"Connections: data non riconosciuta '{connectedRaw}' per {first} {last}");

            list.Add(new LinkedInConnection(
                first, last, url,
                Get(csv, "Email Address", "Email"),
                Get(csv, "Company"),
                Get(csv, "Position"),
                connectedOn));
        }
        return list;
    }

    public static List<LinkedInMessage> ParseMessages(string text, List<string> warnings)
    {
        var list = new List<LinkedInMessage>();
        using var csv = Open(SkipToHeader(text, "CONVERSATION ID"));
        while (csv.Read())
        {
            if (string.Equals(Get(csv, "IS MESSAGE DRAFT"), "Yes", StringComparison.OrdinalIgnoreCase))
                continue;

            list.Add(new LinkedInMessage(
                Get(csv, "CONVERSATION ID"),
                Get(csv, "CONVERSATION TITLE"),
                Get(csv, "FROM"),
                Get(csv, "SENDER PROFILE URL"),
                Get(csv, "TO"),
                SplitUrls(Get(csv, "RECIPIENT PROFILE URLS")),
                DateParsing.ParseTimestamp(Get(csv, "DATE")),
                Get(csv, "SUBJECT"),
                Get(csv, "CONTENT"),
                Get(csv, "FOLDER")));
        }
        return list;
    }

    public static List<LinkedInInvitation> ParseInvitations(string text, List<string> warnings)
    {
        var list = new List<LinkedInInvitation>();
        using var csv = Open(SkipToHeader(text, "From"));
        while (csv.Read())
        {
            list.Add(new LinkedInInvitation(
                Get(csv, "From"),
                Get(csv, "To"),
                DateParsing.ParseTimestamp(Get(csv, "Sent At")),
                Get(csv, "Message"),
                Get(csv, "Direction"),
                Get(csv, "inviterProfileUrl", "Inviter Profile URL"),
                Get(csv, "inviteeProfileUrl", "Invitee Profile URL")));
        }
        return list;
    }

    // ---------- helper ----------

    // CsvHelper 34: i default sono già tolleranti (MalformedData = Recover,
    // FieldCountMismatch = Allow, MissingField = ReturnEmpty). L'intestazione
    // viene letta automaticamente al primo Read().
    private static readonly CsvReaderOptions Options = new()
    {
        HasHeader = true,
        TrimWhitespace = true
    };

    private static CsvReader Open(string text) => CsvReader.FromText(text, Options);

    private static string? Get(CsvReader csv, params string[] names)
    {
        foreach (var name in names)
        {
            // Confronto esatto, poi senza distinzione maiuscole/spazi.
            if (csv.TryGetFieldIndex(name, out var idx))
            {
                var value = csv.GetString(idx);
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
        }
        return null;
    }

    /// <summary>Connections.csv ha alcune righe di note prima dell'intestazione.</summary>
    private static string SkipToHeader(string text, string headerStart)
    {
        var pos = 0;
        while (pos < text.Length)
        {
            var end = text.IndexOf('\n', pos);
            if (end < 0) end = text.Length;
            var line = text.AsSpan(pos, end - pos).TrimStart('\uFEFF').TrimStart().TrimStart('"');
            if (line.StartsWith(headerStart, StringComparison.OrdinalIgnoreCase))
                return text[pos..].TrimStart('\uFEFF');
            pos = end + 1;
        }
        return text;
    }

    private static IReadOnlyList<string> SplitUrls(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
                   .Where(u => u.Contains("linkedin.com", StringComparison.OrdinalIgnoreCase))
                   .ToList();
}
