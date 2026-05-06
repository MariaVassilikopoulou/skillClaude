namespace Ghostbill.Api.Models;

public class MerchantSummary
{
    public string Merchant { get; set; } = string.Empty;
    public int Occurrences { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AverageAmount { get; set; }
    public decimal MinAmount { get; set; }
    public decimal MaxAmount { get; set; }
    public double CadenceDays { get; set; }
    public DateTime FirstChargeDate { get; set; }
    public DateTime LastChargeDate { get; set; }
    public string Classification { get; set; } = string.Empty; // "ghost" | "regular"
    public List<Transaction> Transactions { get; set; } = new();
}
