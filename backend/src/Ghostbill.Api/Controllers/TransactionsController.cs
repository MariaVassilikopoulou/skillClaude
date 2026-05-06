using Ghostbill.Api.Models;
using Ghostbill.Api.Parsing.Abstractions;
using Ghostbill.Api.Parsing.Resolution;
using Ghostbill.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Ghostbill.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TransactionsController : ControllerBase
{
    private readonly ParserResolutionService _resolution;
    private readonly AnalysisService _analysis;
    private readonly ILogger<TransactionsController> _logger;

    private const long MaxFileSize = 10 * 1024 * 1024; // 10 MB

    public TransactionsController(
        ParserResolutionService resolution,
        AnalysisService analysis,
        ILogger<TransactionsController> logger)
    {
        _resolution = resolution;
        _analysis = analysis;
        _logger = logger;
    }

    [HttpPost("analyze")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public IActionResult Analyze([FromForm] IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new ApiErrorResponse
            {
                Message = "No file provided or file is empty.",
                Code = "INVALID_FILE",
            });

        if (file.Length > MaxFileSize)
            return BadRequest(new ApiErrorResponse
            {
                Message = "File exceeds the 10 MB limit.",
                Code = "INVALID_FILE",
            });

        ITransactionFileParser parser;
        try
        {
            parser = _resolution.Resolve(file.FileName);
        }
        catch (NotSupportedException ex)
        {
            return BadRequest(new ApiErrorResponse
            {
                Message = ex.Message,
                Code = "UNSUPPORTED_FORMAT",
            });
        }

        IReadOnlyList<Transaction> transactions;
        try
        {
            using var stream = file.OpenReadStream();
            transactions = parser.Parse(stream, file.FileName);
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("PARSE_ERROR"))
        {
            return BadRequest(new ApiErrorResponse
            {
                Message = ex.Message.Replace("PARSE_ERROR: ", string.Empty),
                Code = "PARSE_ERROR",
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error parsing {FileName}", file.FileName);
            return BadRequest(new ApiErrorResponse
            {
                Message = "Failed to parse the file. Ensure it is a valid bank export.",
                Code = "PARSE_ERROR",
                Details = ex.Message,
            });
        }

        if (transactions.Count == 0)
            return BadRequest(new ApiErrorResponse
            {
                Message = "No transactions found in the file.",
                Code = "NO_DATA_FOUND",
            });

        var result = _analysis.Analyze(transactions);
        return Ok(result);
    }
}

public class ApiErrorResponse
{
    public string Message { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Details { get; set; }
}
