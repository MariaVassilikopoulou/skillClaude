using Ghostbill.Api.Parsing.Abstractions;
using Ghostbill.Api.Parsing.Parsers;
using Ghostbill.Api.Parsing.Resolution;
using Ghostbill.Api.Parsing.Shared;
using Ghostbill.Api.Services;
using System.Text;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.SetIsOriginAllowed(origin =>
                  Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                  uri.Host == "localhost")
              .AllowAnyHeader()
              .AllowAnyMethod()));

// Shared helpers (stateless — singleton)
builder.Services.AddSingleton<HeaderNormalization>();
builder.Services.AddSingleton<ParsingAliases>();
builder.Services.AddSingleton<HeaderDetectionService>();
builder.Services.AddSingleton<ColumnMappingService>();
builder.Services.AddSingleton<ValueParsingService>();
builder.Services.AddSingleton<RowMaterializationService>();
builder.Services.AddSingleton<PdfRowFilter>();

// Parsers
builder.Services.AddScoped<CsvParsingService>();
builder.Services.AddScoped<ITransactionFileParser, CsvFileParserAdapter>();
builder.Services.AddScoped<ITransactionFileParser, ExcelParsingService>();
builder.Services.AddScoped<ITransactionFileParser, JsonParsingService>();
builder.Services.AddScoped<ITransactionFileParser, PdfParsingService>();

// PDF strategies (order = precedence)
builder.Services.AddScoped<IPdfTransactionExtractionStrategy, ColumnLayoutPdfStrategy>();
builder.Services.AddScoped<IPdfTransactionExtractionStrategy, SequentialTablePdfStrategy>();
builder.Services.AddScoped<IPdfTransactionExtractionStrategy, RegexRowPdfStrategy>();

// Core services
builder.Services.AddScoped<ParserResolutionService>();
builder.Services.AddScoped<AnalysisService>();

var app = builder.Build();

app.UseCors();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.Run();
