using Ghostbill.Api.Parsing.Abstractions;

namespace Ghostbill.Api.Parsing.Resolution;

public class ParserResolutionService
{
    private readonly IEnumerable<ITransactionFileParser> _parsers;

    public ParserResolutionService(IEnumerable<ITransactionFileParser> parsers)
    {
        _parsers = parsers;
    }

    public ITransactionFileParser Resolve(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext))
            throw new NotSupportedException($"UNSUPPORTED_FORMAT: no extension on '{fileName}'");

        var parser = _parsers.FirstOrDefault(p => p.CanHandle(ext));
        if (parser == null)
            throw new NotSupportedException($"UNSUPPORTED_FORMAT: no parser for '{ext}'");

        return parser;
    }
}
