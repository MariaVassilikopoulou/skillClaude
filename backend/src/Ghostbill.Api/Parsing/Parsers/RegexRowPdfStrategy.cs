using System.Text.RegularExpressions;
using UglyToad.PdfPig.Content;

namespace Ghostbill.Api.Parsing.Parsers;

/// <summary>
/// Fallback PDF strategy. For each text line, detects a date at/near the start
/// and an amount at the end, treating everything between as the description.
/// Handles Swedish bank formats (comma decimal, space thousands separator).
/// </summary>
public sealed partial class RegexRowPdfStrategy : IPdfTransactionExtractionStrategy
{
    public string Name => "RegexRow";

    // Date anywhere in first 30 chars: YYYY-MM-DD or DD-MM-YYYY or DD/MM/YYYY
    [GeneratedRegex(
        @"(?<date>\d{4}[-/]\d{2}[-/]\d{2}|\d{2}[-/]\d{2}[-/]\d{4})",
        RegexOptions.None)]
    private static partial Regex DatePattern();

    // Amount at end of string: optional minus, digits, optional space-thousands, comma/dot decimal
    // Handles: -134,90  -1 234,56  134.90  -1234.56  1 234
    [GeneratedRegex(
        @"(?<amount>-?\d[\d ]*[,\.]\d{2,}|-?\d{3,})\s*$",
        RegexOptions.None)]
    private static partial Regex AmountAtEnd();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpace();

    public bool TryExtract(Page page, out IReadOnlyList<IReadOnlyList<string>> rows)
    {
        rows = Array.Empty<IReadOnlyList<string>>();

        var lines = GetLines(page);
        var result = new List<IReadOnlyList<string>>();

        foreach (var line in lines)
        {
            var row = TryParseLine(line);
            if (row != null) result.Add(row);
        }

        if (result.Count == 0) return false;
        rows = result;
        return true;
    }

    private static string[]? TryParseLine(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.Length < 8) return null;

        // Find date in first 40 chars
        var dateMatch = DatePattern().Match(trimmed[..Math.Min(40, trimmed.Length)]);
        if (!dateMatch.Success) return null;

        var date = dateMatch.Value;
        var afterDate = trimmed[(dateMatch.Index + dateMatch.Length)..].Trim();
        if (afterDate.Length < 2) return null;

        // Find amount at end
        var amountMatch = AmountAtEnd().Match(afterDate);
        if (!amountMatch.Success) return null;

        var amount = amountMatch.Groups["amount"].Value.Replace(" ", "");
        var description = afterDate[..amountMatch.Index].Trim();

        // Description must have some content
        if (description.Length == 0) return null;

        // Skip lines that are clearly headers or noise
        var descLower = description.ToLowerInvariant();
        if (descLower.Contains("saldo") || descLower.Contains("balance") ||
            descLower.Contains("kontohavare") || descLower.Contains("datum"))
            return null;

        return new[] { date, description, amount };
    }

    /// <summary>
    /// Groups PDF words into logical text lines by Y coordinate.
    /// </summary>
    private static IReadOnlyList<string> GetLines(Page page)
    {
        var wordsByY = page.GetWords()
            .GroupBy(w => Math.Round(w.BoundingBox.Bottom, 0))
            .OrderByDescending(g => g.Key);

        return wordsByY
            .Select(g => string.Join(" ",
                g.OrderBy(w => w.BoundingBox.Left)
                 .Select(w => w.Text)))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();
    }
}
