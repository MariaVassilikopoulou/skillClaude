namespace Ghostbill.Api.Parsing.Shared;

public class HeaderDetectionService
{
    private readonly HeaderNormalization _norm;
    private readonly ParsingAliases _aliases;

    public HeaderDetectionService(HeaderNormalization norm, ParsingAliases aliases)
    {
        _norm = norm;
        _aliases = aliases;
    }

    /// <summary>
    /// Scans up to the first 20 rows to find the best header row.
    /// Returns the row index (0-based) and the raw header cells.
    /// Returns -1 if no header row found (use positional fallback).
    /// </summary>
    public (int rowIndex, string[] headers) Detect(IReadOnlyList<string[]> rows)
    {
        int limit = Math.Min(20, rows.Count);
        int bestIndex = -1;
        int bestScore = 0;
        string[] bestHeaders = Array.Empty<string>();

        for (int i = 0; i < limit; i++)
        {
            var row = rows[i];
            int score = ScoreRow(row);
            if (score > bestScore)
            {
                bestScore = score;
                bestIndex = i;
                bestHeaders = row;
            }
        }

        // Require at least 2 recognized fields (date + description or date + amount)
        return bestScore >= 2 ? (bestIndex, bestHeaders) : (-1, Array.Empty<string>());
    }

    private int ScoreRow(string[] row)
    {
        var seen = new HashSet<string>();
        foreach (var cell in row)
        {
            var normalized = _norm.Normalize(cell);
            var canonical = _aliases.ResolveCanonical(normalized);
            if (canonical != null)
                seen.Add(canonical);
        }
        return seen.Count;
    }
}
