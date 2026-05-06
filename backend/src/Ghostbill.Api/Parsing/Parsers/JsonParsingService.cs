using System.Globalization;
using System.Text;
using System.Text.Json;
using Ghostbill.Api.Models;
using Ghostbill.Api.Parsing.Abstractions;
using Ghostbill.Api.Parsing.Shared;

namespace Ghostbill.Api.Parsing.Parsers;

public class JsonParsingService : ITransactionFileParser
{
    private readonly ValueParsingService _values;
    private readonly HeaderNormalization _norm;
    private readonly ParsingAliases _aliases;

    // Accepted JSON property aliases per field
    private static readonly string[] DateKeys = { "date", "transactionDate", "postedDate" };
    private static readonly string[] DescriptionKeys = { "description", "text", "merchant", "name" };
    private static readonly string[] AmountKeys = { "amount", "value" };

    public JsonParsingService(
        ValueParsingService values,
        HeaderNormalization norm,
        ParsingAliases aliases)
    {
        _values = values;
        _norm = norm;
        _aliases = aliases;
    }

    public bool CanHandle(string extension) =>
        extension.Equals(".json", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<Transaction> Parse(Stream stream, string fileName)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true),
            detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var json = reader.ReadToEnd();

        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"PARSE_ERROR: invalid JSON — {ex.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;

            IEnumerable<JsonElement> elements;

            if (root.ValueKind == JsonValueKind.Array)
            {
                elements = root.EnumerateArray();
            }
            else if (root.ValueKind == JsonValueKind.Object &&
                     root.TryGetProperty("transactions", out var txProp) &&
                     txProp.ValueKind == JsonValueKind.Array)
            {
                elements = txProp.EnumerateArray();
            }
            else
            {
                throw new InvalidOperationException(
                    "PARSE_ERROR: unsupported JSON shape — expected array or {transactions:[]}");
            }

            var transactions = new List<Transaction>();
            foreach (var el in elements)
            {
                var tx = ParseElement(el);
                if (tx != null) transactions.Add(tx);
            }
            return transactions;
        }
    }

    private Transaction? ParseElement(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;

        // Build a case-insensitive property map
        var props = el.EnumerateObject()
            .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Value, StringComparer.OrdinalIgnoreCase);

        string? FindValue(string[] keys)
        {
            foreach (var key in keys)
                if (props.TryGetValue(key, out var val))
                    return ExtractString(val);
            return null;
        }

        var dateRaw = FindValue(DateKeys);
        if (dateRaw == null) throw new InvalidOperationException("PARSE_ERROR: missing date field");

        var amountRaw = FindValue(AmountKeys);
        if (amountRaw == null) throw new InvalidOperationException("PARSE_ERROR: missing amount field");

        var date = _values.ParseDate(dateRaw);
        if (date == null) return null;

        var amount = _values.ParseAmount(amountRaw);
        if (amount == null) return null;

        var description = FindValue(DescriptionKeys) ?? string.Empty;

        return new Transaction { Date = date.Value, Description = description, Amount = amount.Value };
    }

    private static string? ExtractString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString(),
        JsonValueKind.Number => el.GetDecimal().ToString(CultureInfo.InvariantCulture),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => null,
    };
}
