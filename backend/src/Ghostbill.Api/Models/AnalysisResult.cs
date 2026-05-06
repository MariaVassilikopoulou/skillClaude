namespace Ghostbill.Api.Models;

public class AnalysisResult
{
    public List<MerchantSummary> Merchants { get; set; } = new();
    public int TotalTransactionsAnalyzed { get; set; }
    public int TotalRecurringCharges { get; set; }
    public decimal TotalGhostSpend { get; set; }
    public decimal TotalRegularSpend { get; set; }
    public List<Transaction> RecentTransactions { get; set; } = new();
}
