using System.Globalization;
using System.Text;

namespace Ghostbill.Api.Parsing.Shared;

public class HeaderNormalization
{
    public string Normalize(string raw)
    {
        var lower = raw.Trim().ToLowerInvariant();
        var normalized = RemoveDiacritics(lower);
        // Remove non-alphanumeric except space
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (char.IsLetterOrDigit(c) || c == ' ')
                sb.Append(c);
            else
                sb.Append(' ');
        }
        // Collapse whitespace
        var result = sb.ToString();
        while (result.Contains("  "))
            result = result.Replace("  ", " ");
        return result.Trim();
    }

    private static string RemoveDiacritics(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
