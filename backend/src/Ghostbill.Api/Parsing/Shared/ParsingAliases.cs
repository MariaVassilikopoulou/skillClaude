namespace Ghostbill.Api.Parsing.Shared;

public class ParsingAliases
{
    public static readonly IReadOnlyDictionary<string, string> DateAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["transaktionsdag"] = "date",
            ["transactiondate"] = "date",
            ["bokforingsdag"] = "date",
            ["bokfortsdag"] = "date",
            ["posteddate"] = "date",
            ["date"] = "date",
            ["valutadag"] = "date",
            ["valuedate"] = "date",
            ["datum"] = "date",
            ["txn date"] = "date",
            ["transaction date"] = "date",
            ["posted date"] = "date",
            ["value date"] = "date",
        };

    public static readonly IReadOnlyDictionary<string, string> DescriptionAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["beskrivning"] = "description",
            ["description"] = "description",
            ["text"] = "description",
            ["merchant"] = "description",
            ["name"] = "description",
            ["referens"] = "description",
            ["reference"] = "description",
            ["mottagare"] = "description",
            ["avsandare"] = "description",
        };

    public static readonly IReadOnlyDictionary<string, string> AmountAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["belopp"] = "amount",
            ["amount"] = "amount",
            ["value"] = "amount",
            ["debit"] = "amount",
            ["kredit"] = "amount",
            ["summa"] = "amount",
        };

    public string? ResolveCanonical(string normalizedHeader)
    {
        if (DateAliases.TryGetValue(normalizedHeader, out var d)) return d;
        if (DescriptionAliases.TryGetValue(normalizedHeader, out var desc)) return desc;
        if (AmountAliases.TryGetValue(normalizedHeader, out var a)) return a;
        return null;
    }
}
