using Ghostbill.Api.Models;

namespace Ghostbill.Api.Parsing.Shared;

public class RowMaterializationService
{
    private readonly ValueParsingService _values;

    public RowMaterializationService(ValueParsingService values)
    {
        _values = values;
    }

    /// <summary>
    /// Converts a string[] row to a Transaction using the provided column map.
    /// Returns null and adds to skippedReasons if the row cannot be materialized.
    /// </summary>
    public Transaction? Materialize(string[] row, Dictionary<string, int> colMap, List<string> skippedReasons)
    {
        if (!colMap.TryGetValue("date", out int dateIdx) ||
            !colMap.TryGetValue("amount", out int amountIdx))
        {
            skippedReasons.Add("Missing required column mapping (date or amount)");
            return null;
        }

        if (dateIdx >= row.Length || amountIdx >= row.Length)
        {
            skippedReasons.Add($"Row too short: length={row.Length}");
            return null;
        }

        var dateVal = _values.ParseDate(row[dateIdx]);
        if (dateVal == null)
        {
            skippedReasons.Add($"Unparseable date: '{row[dateIdx]}'");
            return null;
        }

        var amountVal = _values.ParseAmount(row[amountIdx]);
        if (amountVal == null)
        {
            skippedReasons.Add($"Unparseable amount: '{row[amountIdx]}'");
            return null;
        }

        string description = string.Empty;
        if (colMap.TryGetValue("description", out int descIdx) && descIdx < row.Length)
            description = row[descIdx].Trim();

        return new Transaction
        {
            Date = dateVal.Value,
            Description = description,
            Amount = amountVal.Value,
        };
    }
}
