using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Crm.Infrastructure.Import;

public static class LinkedInUrl
{
    /// <summary>
    /// Restituisce l'URL canonico (https://www.linkedin.com/in/slug) e una chiave in minuscolo
    /// usata per confrontare profili tra file diversi e tra import successivi.
    /// </summary>
    public static (string Url, string Key)? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var s = raw.Trim();
        if (!s.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            s = "https://" + s.TrimStart('/');

        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri)) return null;
        if (!uri.Host.EndsWith("linkedin.com", StringComparison.OrdinalIgnoreCase)) return null;

        var path = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
        if (path.Length == 0) return null;

        var url = "https://www.linkedin.com" + path;
        return (url, url.ToLowerInvariant());
    }

    /// <summary>
    /// Alcuni file (es. messages.csv) usano ID opachi tipo /in/ACoAAB... invece dello slug:
    /// in quel caso si può tentare un abbinamento per nome.
    /// </summary>
    public static bool IsOpaque(string key) => key.Contains("/in/acoa", StringComparison.Ordinal);
}

public static class CompanyName
{
    private static readonly string[] LegalSuffixes =
    [
        " s.r.l.s", " srls", " s.r.l", " srl", " s.p.a", " spa", " s.a.s", " sas", " s.n.c", " snc",
        " inc", " ltd", " llc", " gmbh", " ag", " s.a", " sa", " b.v", " bv", " plc", " corp"
    ];

    public static string Normalize(string name)
    {
        var s = Regex.Replace(name.Trim().ToLowerInvariant(), @"\s+", " ");
        s = s.TrimEnd('.', ',', ' ');
        foreach (var suffix in LegalSuffixes)
        {
            if (s.EndsWith(suffix, StringComparison.Ordinal))
            {
                s = s[..^suffix.Length].TrimEnd(',', ' ', '.');
                break;
            }
        }
        return s.Length == 0 ? name.Trim().ToLowerInvariant() : s;
    }
}

public static class PersonName
{
    /// <summary>Chiave di confronto: minuscolo, senza accenti, spazi compattati.</summary>
    public static string Key(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "";
        var decomposed = fullName.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ");
    }

    public static (string First, string Last) Split(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return ("", "");
        var parts = fullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1 ? (parts[0], "") : (parts[0], parts[1]);
    }
}

public static class DateParsing
{
    private static readonly string[] DateFormats =
        ["dd MMM yyyy", "d MMM yyyy", "yyyy-MM-dd", "M/d/yyyy", "M/d/yy"];

    private static readonly string[] TimestampFormats =
    [
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm:ss",
        "M/d/yy, h:mm tt", "M/d/yyyy, h:mm tt", "M/d/yy, h:mm:ss tt", "M/d/yy h:mm tt"
    ];

    public static DateOnly? ParseDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = Clean(s);
        if (DateOnly.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return DateOnly.FromDateTime(dt);
        return null;
    }

    /// <summary>Le date senza fuso vengono considerate UTC (messages.csv usa già "UTC").</summary>
    public static DateTimeOffset? ParseTimestamp(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = Clean(s);
        if (s.EndsWith(" UTC", StringComparison.OrdinalIgnoreCase)) s = s[..^4];

        if (DateTime.TryParseExact(s, TimestampFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
            return new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc));

        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
            return dto.ToUniversalTime();

        return null;
    }

    private static string Clean(string s) => s.Replace('\u202F', ' ').Replace('\u00A0', ' ').Trim();
}
