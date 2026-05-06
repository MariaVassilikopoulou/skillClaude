using System.Text.RegularExpressions;
using UglyToad.PdfPig.Content;

namespace Ghostbill.Api.Parsing.Parsers;

public sealed partial class SequentialTablePdfStrategy : IPdfTransactionExtractionStrategy
{
    public string Name => "SequentialTable";

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}")]
    private static partial Regex AnyDateRegex();

    [GeneratedRegex(
        @"(?<date>\d{4}-\d{2}-\d{2})(?<description>.*?)(?<transactionId>TXN\d+)(?<type>Debit|Credit)(?<amount>[\+\-]?\d[\d,\.]*)(?<currency>[A-Z]{3})(?<balance>[\+\-]?\d[\d,\.]*)(?=(?:\d{4}-\d{2}-\d{2})|$)",
        RegexOptions.Singleline)]
    private static partial Regex SequentialRecordRegex();

    public bool TryExtract(Page page, out IReadOnlyList<IReadOnlyList<string>> rows)
    {
        rows = Array.Empty<IReadOnlyList<string>>();

        var text = string.Join(" ", page.GetWords().OrderBy(w => -w.BoundingBox.Bottom).ThenBy(w => w.BoundingBox.Left).Select(w => w.Text));
        if (!AnyDateRegex().IsMatch(text)) return false;

        var matches = SequentialRecordRegex().Matches(text);
        if (matches.Count == 0) return false;

        var result = new List<IReadOnlyList<string>>();
        foreach (Match m in matches)
        {
            var type = m.Groups["type"].Value;
            var raw = m.Groups["amount"].Value;
            // Debit = outgoing (negative), Credit = incoming (positive)
            var amount = type == "Debit" ? $"-{raw}" : raw;
            result.Add(new[] { m.Groups["date"].Value, m.Groups["description"].Value.Trim(), amount });
        }

        if (result.Count == 0) return false;
        rows = result;
        return true;
    }
}
