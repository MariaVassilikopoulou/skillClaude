using UglyToad.PdfPig.Content;

namespace Ghostbill.Api.Parsing.Parsers;

public interface IPdfTransactionExtractionStrategy
{
    string Name { get; }
    bool TryExtract(Page page, out IReadOnlyList<IReadOnlyList<string>> rows);
}
