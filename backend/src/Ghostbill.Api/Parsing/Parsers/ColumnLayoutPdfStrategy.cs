using System.Text.RegularExpressions;
using UglyToad.PdfPig.Content;

namespace Ghostbill.Api.Parsing.Parsers;

/// <summary>
/// Extracts transactions from Swedbank-style column-layout PDFs.
/// Handles 3 date columns (Bokföringsdag, Transaktionsdag, Valutadag),
/// a Referens column, a Beskrivning column, Belopp, and Bokfört saldo.
/// Uses the first date as booking date, second-to-last amount as Belopp
/// (the last amount is always the running balance), and description words
/// between the last date column and the Belopp column.
/// </summary>
public sealed partial class ColumnLayoutPdfStrategy : IPdfTransactionExtractionStrategy
{
    public string Name => "ColumnLayout";

    private const double RowYTolerance = 2.5;
    private const double MinWordLeft = 30;
    private const int MinRowsRequired = 3;

    // Matches Swedish date format yyyy-MM-dd only
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")]
    private static partial Regex DateRegex();

    // Matches Swedish-format decimal amounts: "-218,24", "500,00", "2 500,00" (partial match on "500,00")
    [GeneratedRegex(@"^-?\d[\d ,\.]*[,\.]\d{2}$")]
    private static partial Regex AmountRegex();

    // Matches a numeric prefix word that is part of a split amount like "2" in "2 500,00"
    [GeneratedRegex(@"^-?\d{1,3}$")]
    private static partial Regex NumericPrefixRegex();

    public bool TryExtract(Page page, out IReadOnlyList<IReadOnlyList<string>> rows)
    {
        rows = Array.Empty<IReadOnlyList<string>>();

        var words = page.GetWords()
            .Where(w => w.BoundingBox.Left >= MinWordLeft && !string.IsNullOrWhiteSpace(w.Text))
            .ToList();

        if (words.Count < 10) return false;

        var lines = GroupIntoLines(words);
        if (lines.Count < MinRowsRequired) return false;

        var result = new List<IReadOnlyList<string>>();

        foreach (var line in lines)
        {
            var sorted = line.OrderBy(w => w.left).ToList();

            var dateWords = sorted.Where(w => DateRegex().IsMatch(w.text)).ToList();
            if (!dateWords.Any()) continue;

            var amountWords = sorted.Where(w => AmountRegex().IsMatch(w.text)).ToList();
            if (!amountWords.Any()) continue;

            // First date = Bokföringsdag (the booking date we care about)
            var dateWord = dateWords.First();

            // Last date = Valutadag — description starts after this
            var lastDate = dateWords.Last();

            // Swedbank PDFs have two amount columns per row:
            //   second-to-last = Belopp (transaction amount)
            //   last           = Bokfört saldo (running balance — we discard this)
            var belopWord = amountWords.Count >= 2
                ? amountWords[amountWords.Count - 2]
                : amountWords.Last();

            // Description = words between the last date column and the Belopp column
            var descWords = sorted
                .Where(w => w.left > lastDate.left + 5 && w.left < belopWord.left - 5)
                .ToList();

            // Handle split amounts like "2 500,00" where "2" appears as a separate word.
            // If the last description word is a short numeric prefix immediately adjacent
            // to the Belopp word, strip it from the description and prepend it to the amount.
            string amount = belopWord.text;
            if (descWords.Count > 0)
            {
                var lastDescWord = descWords[descWords.Count - 1];
                if (NumericPrefixRegex().IsMatch(lastDescWord.text) &&
                    belopWord.left - lastDescWord.right < 15)
                {
                    descWords = descWords.Take(descWords.Count - 1).ToList();
                    amount = lastDescWord.text + " " + belopWord.text;
                }
            }

            var desc = string.Join(" ", descWords.Select(w => w.text)).Trim();
            if (string.IsNullOrWhiteSpace(desc)) continue;

            result.Add(new[] { dateWord.text, desc, amount });
        }

        if (result.Count < MinRowsRequired) return false;
        rows = result;
        return true;
    }

    private static List<List<(double left, double right, string text, double y)>> GroupIntoLines(
        IEnumerable<Word> words)
    {
        var lines = new List<List<(double left, double right, string text, double y)>>();

        foreach (var word in words.OrderBy(w => -w.BoundingBox.Bottom).ThenBy(w => w.BoundingBox.Left))
        {
            var y = word.BoundingBox.Bottom;
            var existing = lines.FirstOrDefault(l => Math.Abs(l[0].y - y) <= RowYTolerance);
            var entry = (word.BoundingBox.Left, word.BoundingBox.Right, word.Text, y);

            if (existing != null)
                existing.Add(entry);
            else
                lines.Add(new List<(double, double, string, double)> { entry });
        }

        return lines;
    }
}
