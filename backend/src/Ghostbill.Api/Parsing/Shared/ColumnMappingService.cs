namespace Ghostbill.Api.Parsing.Shared;

public class ColumnMappingService
{
    private readonly HeaderNormalization _norm;
    private readonly ParsingAliases _aliases;

    public ColumnMappingService(HeaderNormalization norm, ParsingAliases aliases)
    {
        _norm = norm;
        _aliases = aliases;
    }

    /// <summary>
    /// Maps canonical field names (date, description, amount) to column indices.
    /// </summary>
    public Dictionary<string, int> Map(string[] headers)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Length; i++)
        {
            var normalized = _norm.Normalize(headers[i]);
            var canonical = _aliases.ResolveCanonical(normalized);
            if (canonical != null && !result.ContainsKey(canonical))
                result[canonical] = i;
        }
        return result;
    }

    /// <summary>
    /// Positional fallback: col 0 = date, col 1 = description, col 2 = amount.
    /// </summary>
    public static Dictionary<string, int> Positional() =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["date"] = 0,
            ["description"] = 1,
            ["amount"] = 2,
        };
}
