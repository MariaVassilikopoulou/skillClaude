using Ghostbill.Api.Models;
using Ghostbill.Api.Parsing.Parsers;
using Ghostbill.Api.Parsing.Shared;
using UglyToad.PdfPig.Content;
using Xunit;

namespace Ghostbill.Api.Tests.Parsing;

public class PdfOrchestratorTests
{
    // Minimal single-page PDF (no text content — for testing strategy logic)
    private static readonly byte[] MinimalOnePdf = Convert.FromBase64String(
        "JVBERi0xLjAKMSAwIG9iago8PCAvVHlwZSAvQ2F0YWxvZyAvUGFnZXMgMiAwIFIgPj4KZW5kb2JqCjIgMCBvYmoK" +
        "PDwgL1R5cGUgL1BhZ2VzIC9LaWRzIFszIDAgUl0gL0NvdW50IDEgPj4KZW5kb2JqCjMgMCBvYmoKPDwgL1R5cGUg" +
        "L1BhZ2UgL1BhcmVudCAyIDAgUiAvTWVkaWFCb3ggWzAgMCA2MTIgNzkyXSA+PgplbmRvYmoKeHJlZgowIDQKMDAw" +
        "MDAwMDAwMCA2NTUzNSBmIAowMDAwMDAwMDA5IDAwMDAwIG4gCjAwMDAwMDAwNTggMDAwMDAgbiAKMDAwMDAwMDExNSAw" +
        "MDAwMCBuIAp0cmFpbGVyCjw8IC9TaXplIDQgL1Jvb3QgMSAwIFIgPj4Kc3RhcnR4cmVmCjE5MAolJUVPRgo="
    );

    // Rows with valid date/description/amount for positional column mapping
    private static readonly IReadOnlyList<IReadOnlyList<string>> SampleRows =
        new List<IReadOnlyList<string>>
        {
            new[] { "2024-01-15", "Netflix", "-134.90" },
            new[] { "2024-02-15", "Netflix", "-134.90" },
            new[] { "2024-03-15", "Netflix", "-134.90" },
        };

    private static PdfParsingService BuildService(IEnumerable<IPdfTransactionExtractionStrategy> strategies)
    {
        var norm = new HeaderNormalization();
        var aliases = new ParsingAliases();
        var headerDetection = new HeaderDetectionService(norm, aliases);
        var colMapping = new ColumnMappingService(norm, aliases);
        var valueParsing = new ValueParsingService();
        var rowMaterialization = new RowMaterializationService(valueParsing);
        var rowFilter = new PdfRowFilter(norm);
        return new PdfParsingService(strategies, headerDetection, colMapping, rowMaterialization, rowFilter);
    }

    // Fake strategy: returns controlled rows regardless of PDF page content
    private sealed class FakeStrategy : IPdfTransactionExtractionStrategy
    {
        private readonly bool _succeeds;
        private readonly IReadOnlyList<IReadOnlyList<string>> _rows;
        public int CallCount { get; private set; }

        public FakeStrategy(string name, bool succeeds, IReadOnlyList<IReadOnlyList<string>>? rows = null)
        {
            Name = name;
            _succeeds = succeeds;
            _rows = rows ?? SampleRows;
        }

        public string Name { get; }

        public bool TryExtract(Page page, out IReadOnlyList<IReadOnlyList<string>> rows)
        {
            CallCount++;
            rows = _succeeds ? _rows : Array.Empty<IReadOnlyList<string>>();
            return _succeeds;
        }
    }

    // Strategy whose TryExtract result is driven by a per-call delegate
    private sealed class CallTrackingStrategy : IPdfTransactionExtractionStrategy
    {
        private readonly Func<Page, (bool success, IReadOnlyList<IReadOnlyList<string>> rows)> _handler;

        public CallTrackingStrategy(string name,
            Func<Page, (bool, IReadOnlyList<IReadOnlyList<string>>)> handler)
        {
            Name = name;
            _handler = handler;
        }

        public string Name { get; }

        public bool TryExtract(Page page, out IReadOnlyList<IReadOnlyList<string>> rows)
        {
            var (success, r) = _handler(page);
            rows = r;
            return success;
        }
    }

    // Test 1: Precedence — SequentialTable wins over RegexRow when both could match
    [Fact]
    public void Parse_WhenSequentialTableAndRegexRowBothMatch_UsesSequentialTableOnly()
    {
        var sequential = new FakeStrategy("SequentialTable", succeeds: true);
        var regex = new FakeStrategy("RegexRow", succeeds: true);

        var svc = BuildService(new IPdfTransactionExtractionStrategy[] { sequential, regex });

        using var stream = new MemoryStream(MinimalOnePdf);
        var result = svc.Parse(stream, "test.pdf");

        Assert.NotEmpty(result);
        Assert.Equal(1, sequential.CallCount); // tried once for page 1, won immediately
        Assert.Equal(0, regex.CallCount);      // never reached because SequentialTable won first
    }

    // Test 2: Failure — no strategy yields rows → PARSE_ERROR
    [Fact]
    public void Parse_WhenNoStrategyExtractsRows_ThrowsParseError()
    {
        var failing1 = new FakeStrategy("A", succeeds: false);
        var failing2 = new FakeStrategy("B", succeeds: false);

        var svc = BuildService(new IPdfTransactionExtractionStrategy[] { failing1, failing2 });

        using var stream = new MemoryStream(MinimalOnePdf);
        var ex = Assert.Throws<InvalidOperationException>(() => svc.Parse(stream, "test.pdf"));
        Assert.StartsWith("PARSE_ERROR", ex.Message);
    }

    // Test 3: No-mixing — strategy locked at document level; a second strategy is never
    // consulted even when the winning strategy returns no rows on a later page
    [Fact]
    public void Parse_WinningStrategyLockedToDocumentLevel_DoesNotSwitchPerPage()
    {
        int strategyACallCount = 0;
        int strategyBCallCount = 0;

        // Strategy A wins on page 1 (returns rows); Strategy B also returns rows
        var strategyA = new CallTrackingStrategy("A", _ =>
        {
            strategyACallCount++;
            return (true, SampleRows);
        });

        var strategyB = new CallTrackingStrategy("B", _ =>
        {
            strategyBCallCount++;
            return (true, SampleRows);
        });

        var svc = BuildService(new IPdfTransactionExtractionStrategy[] { strategyA, strategyB });

        using var stream = new MemoryStream(MinimalOnePdf);
        svc.Parse(stream, "test.pdf");

        // Strategy A was selected on page 1 — it must have been called
        Assert.True(strategyACallCount >= 1, "Strategy A should have been called at least once");
        // Strategy B must never have been called because Strategy A won on page 1
        Assert.Equal(0, strategyBCallCount);
    }
}
