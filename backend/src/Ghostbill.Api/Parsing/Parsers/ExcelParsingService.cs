using ClosedXML.Excel;
using Ghostbill.Api.Models;
using Ghostbill.Api.Parsing.Abstractions;
using Ghostbill.Api.Parsing.Shared;

namespace Ghostbill.Api.Parsing.Parsers;

public class ExcelParsingService : ITransactionFileParser
{
    private readonly HeaderDetectionService _headerDetection;
    private readonly ColumnMappingService _columnMapping;
    private readonly RowMaterializationService _rowMaterialization;

    public ExcelParsingService(
        HeaderDetectionService headerDetection,
        ColumnMappingService columnMapping,
        RowMaterializationService rowMaterialization)
    {
        _headerDetection = headerDetection;
        _columnMapping = columnMapping;
        _rowMaterialization = rowMaterialization;
    }

    public bool CanHandle(string extension) =>
        extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".xls", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<Transaction> Parse(Stream stream, string fileName)
    {
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheet(1);
        var range = worksheet.RangeUsed();
        if (range == null) return Array.Empty<Transaction>();

        var rawRows = range.RowsUsed()
            .Select(row => row.CellsUsed(XLCellsUsedOptions.AllContents)
                .Select(cell => cell.GetFormattedString())
                .ToArray())
            .Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c)))
            .ToList();

        if (rawRows.Count == 0) return Array.Empty<Transaction>();

        var (headerIdx, headers) = _headerDetection.Detect(rawRows);

        Dictionary<string, int> colMap;
        int dataStart;

        if (headerIdx >= 0)
        {
            colMap = _columnMapping.Map(headers);
            dataStart = headerIdx + 1;
        }
        else
        {
            if (rawRows[0].Length < 3)
                throw new InvalidOperationException("PARSE_ERROR: fewer than 3 columns and no header detected");
            colMap = ColumnMappingService.Positional();
            dataStart = 0;
        }

        var transactions = new List<Transaction>();
        var skipped = new List<string>();

        for (int i = dataStart; i < rawRows.Count; i++)
        {
            var tx = _rowMaterialization.Materialize(rawRows[i], colMap, skipped);
            if (tx != null) transactions.Add(tx);
        }

        return transactions;
    }
}
