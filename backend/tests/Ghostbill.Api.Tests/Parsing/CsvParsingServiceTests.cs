using System.Text;
using Ghostbill.Api.Services;
using Xunit;

namespace Ghostbill.Api.Tests.Parsing;

public class CsvParsingServiceTests
{
    private static Stream ToStream(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

    private readonly CsvParsingService _sut = new();

    // Test 1: Comma-separated CSV parses correctly
    [Fact]
    public void Parse_CommaSeparated_ReturnsTransactions()
    {
        var csv = "Date,Description,Amount\n2024-01-15,Netflix,-134.90\n2024-01-16,Spotify,-109.00";
        var result = _sut.Parse(ToStream(csv));

        Assert.Equal(2, result.Count);
        Assert.Equal(new DateTime(2024, 1, 15), result[0].Date);
        Assert.Equal("Netflix", result[0].Description);
        Assert.Equal(-134.90m, result[0].Amount);
    }

    // Test 2: Semicolon-separated CSV parses correctly
    [Fact]
    public void Parse_SemicolonSeparated_ReturnsTransactions()
    {
        var csv = "Datum;Beskrivning;Belopp\n2024-02-01;ICA Maxi;-450.00\n2024-02-05;Coop;-312.50";
        var result = _sut.Parse(ToStream(csv));

        Assert.Equal(2, result.Count);
        Assert.Equal(new DateTime(2024, 2, 1), result[0].Date);
        Assert.Equal("ICA Maxi", result[0].Description);
        Assert.Equal(-450.00m, result[0].Amount);
    }

    // Test 3: CSV with a leading metadata/title line before the header parses correctly
    [Fact]
    public void Parse_WithPreambleBeforeHeader_SkipsPreamble()
    {
        var csv = "Exported from Swedbank 2024-01-31\nDate,Description,Amount\n2024-01-10,HBO Max,-149.00\n2024-01-20,Audible,-139.00";
        var result = _sut.Parse(ToStream(csv));

        Assert.Equal(2, result.Count);
        Assert.Equal("HBO Max", result[0].Description);
        Assert.Equal(-149.00m, result[0].Amount);
    }

    // Test 4: CSV with quoted fields containing delimiters parses correctly
    [Fact]
    public void Parse_QuotedFieldsWithDelimiters_ParsesCorrectly()
    {
        var csv = "Date,Description,Amount\n2024-03-01,\"ACME, Inc.\",-299.00\n2024-03-15,\"Bill's Gym\",-450.00";
        var result = _sut.Parse(ToStream(csv));

        Assert.Equal(2, result.Count);
        Assert.Equal("ACME, Inc.", result[0].Description);
        Assert.Equal(-299.00m, result[0].Amount);
        Assert.Equal("Bill's Gym", result[1].Description);
    }

    // Test 5: Empty file returns empty list without exception
    [Fact]
    public void Parse_EmptyFile_ReturnsEmpty()
    {
        var result = _sut.Parse(ToStream(string.Empty));
        Assert.Empty(result);
    }
}
