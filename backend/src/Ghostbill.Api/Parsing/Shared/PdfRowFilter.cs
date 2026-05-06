namespace Ghostbill.Api.Parsing.Shared;

public class PdfRowFilter
{
    private readonly HeaderNormalization _norm;

    // Exact token matches (after normalize)
    private static readonly HashSet<string> ExactHeaderTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "beskrivning", "referens", "belopp", "bokfortsaldo",
        "transaktionsdag", "bokforingsdag", "valutadag",
    };

    // Exact noise tokens
    private static readonly HashSet<string> ExactNoiseTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "sek",
    };

    // Prefix noise tokens
    private static readonly string[] PrefixNoiseTokens =
    {
        "saldo", "kontohavare", "privatkonto", "transaktioner", "skapad",
    };

    public PdfRowFilter(HeaderNormalization norm)
    {
        _norm = norm;
    }

    public bool LooksLikeHeader(IReadOnlyList<string> cells)
    {
        foreach (var cell in cells)
        {
            var normalized = _norm.Normalize(cell);
            if (ExactHeaderTokens.Contains(normalized))
                return true;
        }
        return false;
    }

    public bool LooksLikeNoise(IReadOnlyList<string> cells)
    {
        foreach (var cell in cells)
        {
            var normalized = _norm.Normalize(cell);
            if (ExactNoiseTokens.Contains(normalized))
                return true;
            foreach (var prefix in PrefixNoiseTokens)
            {
                if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    public IReadOnlyList<string[]> Filter(IEnumerable<string[]> rows)
    {
        var result = new List<string[]>();
        foreach (var row in rows)
        {
            if (row.All(c => string.IsNullOrWhiteSpace(c))) continue;
            if (LooksLikeHeader(row)) continue;
            if (LooksLikeNoise(row)) continue;
            result.Add(row);
        }
        return result;
    }
}
