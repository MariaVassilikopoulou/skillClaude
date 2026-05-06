using Ghostbill.Api.Models;
using Ghostbill.Api.Parsing.Abstractions;
using Ghostbill.Api.Services;

namespace Ghostbill.Api.Parsing.Parsers;

public class CsvFileParserAdapter : ITransactionFileParser
{
    private readonly CsvParsingService _csv;

    public CsvFileParserAdapter(CsvParsingService csv)
    {
        _csv = csv;
    }

    public bool CanHandle(string extension) =>
        extension.Equals(".csv", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<Transaction> Parse(Stream stream, string fileName) =>
        _csv.Parse(stream, fileName);
}
