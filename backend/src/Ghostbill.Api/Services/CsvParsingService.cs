using System.Globalization;
using System.Text;
using Ghostbill.Api.Models;

namespace Ghostbill.Api.Services;

/// <summary>
/// Baseline CSV parser. FROZEN — do not modify after initial implementation.
/// </summary>
public class CsvParsingService
{
    private static readonly char[] CandidateDelimiters = { ';', ',', '\t' };

    public IReadOnlyList<Transaction> Parse(Stream stream, string? fileName = null)
    {
        string content = ReadContent(stream);
        if (string.IsNullOrWhiteSpace(content))
            return Array.Empty<Transaction>();

        var lines = SplitLines(content);
        if (lines.Count == 0)
            return Array.Empty<Transaction>();

        char delimiter = DetectDelimiter(lines);
        var rows = lines.Select(l => SplitRow(l, delimiter)).ToList();

        // Find header row (inspect first 20 rows)
        int headerIdx = FindHeaderRow(rows);
        Dictionary<string, int> colMap;

        if (headerIdx >= 0)
        {
            colMap = MapColumns(rows[headerIdx]);
        }
        else
        {
            // Positional fallback
            colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["date"] = 0, ["description"] = 1, ["amount"] = 2,
            };
            headerIdx = -1;
        }

        var transactions = new List<Transaction>();
        for (int i = headerIdx + 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.All(string.IsNullOrWhiteSpace)) continue;

            var tx = TryMaterialize(row, colMap);
            if (tx != null) transactions.Add(tx);
        }

        return transactions;
    }

    private static string ReadContent(Stream stream)
    {
        // Try UTF-8 strict first, fall back to Windows-1252
        try
        {
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true), leaveOpen: true);
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            stream.Seek(0, SeekOrigin.Begin);
            var enc = Encoding.GetEncoding(1252);
            using var reader = new StreamReader(stream, enc, leaveOpen: true);
            return reader.ReadToEnd();
        }
    }

    private static IReadOnlyList<string> SplitLines(string content)
    {
        var lines = content.Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();
        return lines;
    }

    private static char DetectDelimiter(IReadOnlyList<string> lines)
    {
        int inspect = Math.Min(12, lines.Count);
        var scores = new Dictionary<char, (int multiCol, double avgCols, int variability)>();

        foreach (char delim in CandidateDelimiters)
        {
            var colCounts = new List<int>();
            for (int i = 0; i < inspect; i++)
            {
                var parts = SplitRow(lines[i], delim);
                colCounts.Add(parts.Length);
            }
            int multiCol = colCounts.Count(c => c >= 3);
            double avg = colCounts.Average();
            int variability = colCounts.Max() - colCounts.Min();
            scores[delim] = (multiCol, avg, variability);
        }

        // Pick best: 1) most multiColRows 2) highest avg 3) lowest variability
        char best = ',';
        int bestMulti = -1;
        double bestAvg = -1;
        int bestVar = int.MaxValue;

        foreach (var kv in scores)
        {
            var (multi, avg, var) = kv.Value;
            if (multi > bestMulti ||
                (multi == bestMulti && avg > bestAvg) ||
                (multi == bestMulti && avg == bestAvg && var < bestVar))
            {
                best = kv.Key;
                bestMulti = multi;
                bestAvg = avg;
                bestVar = var;
            }
        }

        // Default to comma if no strong signal
        return bestMulti < 2 ? ',' : best;
    }

    private static string[] SplitRow(string line, char delimiter)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++; // skip escaped quote
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == delimiter)
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
        }

        fields.Add(current.ToString());
        return fields.ToArray();
    }

    private static int FindHeaderRow(IReadOnlyList<string[]> rows)
    {
        int limit = Math.Min(20, rows.Count);
        int bestIdx = -1;
        int bestScore = 0;

        for (int i = 0; i < limit; i++)
        {
            int score = ScoreHeaderRow(rows[i]);
            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        return bestScore >= 2 ? bestIdx : -1;
    }

    private static int ScoreHeaderRow(string[] row)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in row)
        {
            var normalized = NormalizeHeader(cell);
            var canonical = ResolveAlias(normalized);
            if (canonical != null) seen.Add(canonical);
        }
        return seen.Count;
    }

    private static string NormalizeHeader(string raw) =>
        raw.Trim().ToLowerInvariant()
           .Replace("å", "a").Replace("ä", "a").Replace("ö", "o")
           .Replace("_", " ").Replace("-", " ")
           .Trim();

    private static string? ResolveAlias(string normalized) => normalized switch
    {
        "transaktionsdag" or "transactiondate" or "bokforingsdag" or "bokfortsdag"
            or "posteddate" or "date" or "valutadag" or "valuedate" or "datum"
            or "txn date" or "transaction date" or "posted date" or "value date" => "date",
        "beskrivning" or "description" or "text" or "merchant" or "name"
            or "referens" or "reference" or "mottagare" or "avsandare" => "description",
        "belopp" or "amount" or "value" or "debit" or "kredit" or "summa" => "amount",
        _ => null,
    };

    private static Dictionary<string, int> MapColumns(string[] headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Length; i++)
        {
            var canonical = ResolveAlias(NormalizeHeader(headers[i]));
            if (canonical != null && !map.ContainsKey(canonical))
                map[canonical] = i;
        }
        return map;
    }

    private static Transaction? TryMaterialize(string[] row, Dictionary<string, int> colMap)
    {
        if (!colMap.TryGetValue("date", out int di) ||
            !colMap.TryGetValue("amount", out int ai))
            return null;

        if (di >= row.Length || ai >= row.Length) return null;

        var date = ParseDate(row[di]);
        if (date == null) return null;

        var amount = ParseAmount(row[ai]);
        if (amount == null) return null;

        string desc = string.Empty;
        if (colMap.TryGetValue("description", out int desi) && desi < row.Length)
            desc = row[desi].Trim();

        return new Transaction { Date = date.Value, Description = desc, Amount = amount.Value };
    }

    internal static DateTime? ParseDate(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string[] formats = {
            "yyyy-MM-dd", "yyyy/MM/dd", "dd-MM-yyyy", "dd/MM/yyyy",
            "MM/dd/yyyy", "MM-dd-yyyy", "yyyyMMdd",
        };
        if (DateTime.TryParseExact(raw.Trim(), formats, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var d)) return d;
        if (DateTime.TryParse(raw.Trim(), out d)) return d;
        return null;
    }

    internal static decimal? ParseAmount(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim().Replace("kr", "").Replace("SEK", "").Replace("$", "")
                   .Replace("€", "").Replace("£", "").Trim();
        bool neg = s.StartsWith('(') && s.EndsWith(')');
        if (neg) s = s[1..^1];
        if (s.StartsWith('-')) { neg = !neg; s = s[1..].Trim(); }

        if (s.Contains(',') && s.Contains('.'))
        {
            if (s.LastIndexOf(',') > s.LastIndexOf('.'))
                s = s.Replace(".", "").Replace(",", ".");
            else
                s = s.Replace(",", "");
        }
        else if (s.Contains(','))
        {
            var parts = s.Split(',');
            s = parts.Length == 2 && parts[1].Length <= 2
                ? s.Replace(",", ".") : s.Replace(",", "");
        }

        if (!decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
            return null;
        return neg ? -v : v;
    }
}
