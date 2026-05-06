using Ghostbill.Api.Models;
using Ghostbill.Api.Parsing.Abstractions;
using Ghostbill.Api.Parsing.Shared;
using UglyToad.PdfPig;

namespace Ghostbill.Api.Parsing.Parsers;

public class PdfParsingService : ITransactionFileParser
{
    private readonly IEnumerable<IPdfTransactionExtractionStrategy> _strategies;
    private readonly HeaderDetectionService _headerDetection;
    private readonly ColumnMappingService _columnMapping;
    private readonly RowMaterializationService _rowMaterialization;
    private readonly PdfRowFilter _rowFilter;

    public PdfParsingService(
        IEnumerable<IPdfTransactionExtractionStrategy> strategies,
        HeaderDetectionService headerDetection,
        ColumnMappingService columnMapping,
        RowMaterializationService rowMaterialization,
        PdfRowFilter rowFilter)
    {
        _strategies = strategies;
        _headerDetection = headerDetection;
        _columnMapping = columnMapping;
        _rowMaterialization = rowMaterialization;
        _rowFilter = rowFilter;
    }

    public bool CanHandle(string extension) =>
        extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<Transaction> Parse(Stream stream, string fileName)
    {
        using var pdf = PdfDocument.Open(stream);

        // Determine winning strategy at document level (first winner)
        IPdfTransactionExtractionStrategy? winningStrategy = null;
        var allRows = new List<IReadOnlyList<string>>();

        // Try each strategy on the first page to find document-level winner
        var firstPage = pdf.GetPage(1);
        foreach (var strategy in _strategies)
        {
            if (strategy.TryExtract(firstPage, out var firstPageRows) && firstPageRows.Count > 0)
            {
                winningStrategy = strategy;
                foreach (var r in firstPageRows)
                    allRows.Add(r);
                break;
            }
        }

        if (winningStrategy == null)
        {
            // Include a sample of extracted text to help diagnose the issue
            var sample = string.Join(" | ", firstPage.GetWords().Take(30).Select(w => w.Text));
            throw new InvalidOperationException(
                $"PARSE_ERROR: no machine-readable transaction data found in PDF. " +
                $"First page sample: [{sample}]");
        }

        // Apply winning strategy to remaining pages
        for (int p = 2; p <= pdf.NumberOfPages; p++)
        {
            var page = pdf.GetPage(p);
            if (winningStrategy.TryExtract(page, out var pageRows))
            {
                foreach (var r in pageRows)
                    allRows.Add(r);
            }
        }

        // Convert IReadOnlyList<string> rows to string[]
        var stringArrayRows = allRows.Select(r => r.ToArray()).ToList();

        // Filter noise/header rows
        var filtered = _rowFilter.Filter(stringArrayRows);

        if (filtered.Count == 0)
            throw new InvalidOperationException("PARSE_ERROR: no rows remaining after filtering");

        // Header detection on filtered rows
        var (headerIdx, headers) = _headerDetection.Detect(filtered);
        Dictionary<string, int> colMap;
        int dataStart;

        if (headerIdx >= 0)
        {
            colMap = _columnMapping.Map(headers);
            dataStart = headerIdx + 1;
        }
        else
        {
            colMap = ColumnMappingService.Positional();
            dataStart = 0;
        }

        var transactions = new List<Transaction>();
        var skipped = new List<string>();

        for (int i = dataStart; i < filtered.Count; i++)
        {
            var tx = _rowMaterialization.Materialize(filtered[i], colMap, skipped);
            if (tx != null) transactions.Add(tx);
        }

        return transactions;
    }
}
