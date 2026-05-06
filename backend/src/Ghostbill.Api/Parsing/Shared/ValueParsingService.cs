using System.Globalization;

namespace Ghostbill.Api.Parsing.Shared;

public class ValueParsingService
{
    private static readonly string[] DateFormats =
    {
        "yyyy-MM-dd", "yyyy/MM/dd", "dd-MM-yyyy", "dd/MM/yyyy",
        "MM/dd/yyyy", "MM-dd-yyyy", "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ssZ", "yyyyMMdd", "dd MMM yyyy", "MMM dd yyyy",
        "MMM d yyyy", "d MMM yyyy",
    };

    public DateTime? ParseDate(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var trimmed = raw.Trim();

        if (DateTime.TryParseExact(trimmed, DateFormats,
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return exact;

        if (DateTime.TryParse(trimmed, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var parsed))
            return parsed;

        return null;
    }

    public decimal? ParseAmount(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var s = raw.Trim();
        // Handle parentheses as negative: (1234.56) or (1.234,56)
        bool negative = s.StartsWith('(') && s.EndsWith(')');
        if (negative) s = s[1..^1];

        // Strip currency symbols
        s = s.Replace("$", "").Replace("€", "").Replace("£", "")
             .Replace("kr", "").Replace("SEK", "").Trim();

        // Remove leading minus after stripping symbols
        if (s.StartsWith('-'))
        {
            negative = !negative; // double negative = positive if parenthesized
            s = s[1..].Trim();
        }

        // Detect European format: 1.234,56
        if (s.Contains(',') && s.Contains('.'))
        {
            int commaIdx = s.LastIndexOf(',');
            int dotIdx = s.LastIndexOf('.');
            if (commaIdx > dotIdx)
            {
                // European: dots are thousand separators, comma is decimal
                s = s.Replace(".", "").Replace(",", ".");
            }
            else
            {
                // US: commas are thousand separators
                s = s.Replace(",", "");
            }
        }
        else if (s.Contains(','))
        {
            // Could be European decimal or thousand separator
            var parts = s.Split(',');
            if (parts.Length == 2 && parts[1].Length <= 2)
                s = s.Replace(",", ".");
            else
                s = s.Replace(",", "");
        }

        if (!decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
            return null;

        return negative ? -result : result;
    }
}
