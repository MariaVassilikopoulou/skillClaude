using System.Text.RegularExpressions;
using Ghostbill.Api.Models;

namespace Ghostbill.Api.Services;

public class AnalysisService
{
    private static readonly Regex NormRegex = new(@"[^A-ZÅÄÖ ]", RegexOptions.Compiled);

    public AnalysisResult Analyze(IReadOnlyList<Transaction> transactions)
    {
        // Only outgoing (negative) transactions
        var outgoing = transactions.Where(t => t.Amount < 0).ToList();

        // Group by normalized merchant
        var groups = outgoing
            .GroupBy(t => NormalizeMerchant(t.Description))
            .ToList();

        var merchants = new List<MerchantSummary>();

        foreach (var group in groups)
        {
            var txList = group.OrderBy(t => t.Date).ToList();
            if (txList.Count < 2) continue;

            // Compute cadence
            var intervals = new List<double>();
            for (int i = 1; i < txList.Count; i++)
                intervals.Add((txList[i].Date - txList[i - 1].Date).TotalDays);

            double avgInterval = intervals.Average();
            if (avgInterval < 7 || avgInterval > 40) continue;

            var amounts = txList.Select(t => Math.Abs(t.Amount)).ToList();
            decimal mean = amounts.Average();
            decimal max = amounts.Max();
            decimal min = amounts.Min();
            decimal amountVariance = mean == 0 ? 0 : (max - min) / mean;

            double maxInterval = intervals.Max();
            double minInterval = intervals.Min();
            double intervalVariance = maxInterval - minInterval;

            string classification;
            if (txList.Count >= 3 && amountVariance <= 0.03m && intervalVariance <= 5)
                classification = "ghost";
            else if (amountVariance <= 0.35m && intervalVariance <= 12)
                classification = "regular";
            else
                continue;

            string displayName = GetDisplayName(txList);
            decimal total = amounts.Sum();

            merchants.Add(new MerchantSummary
            {
                Merchant = displayName,
                Occurrences = txList.Count,
                TotalAmount = total,
                AverageAmount = amounts.Average(),
                MinAmount = min,
                MaxAmount = max,
                CadenceDays = avgInterval,
                FirstChargeDate = txList.First().Date,
                LastChargeDate = txList.Last().Date,
                Classification = classification,
                Transactions = txList,
            });
        }

        // Sort: TotalAmount desc, then Merchant asc
        merchants = merchants
            .OrderByDescending(m => m.TotalAmount)
            .ThenBy(m => m.Merchant)
            .ToList();

        // 8 most recent transactions from all qualifying groups, date desc
        var recentTx = merchants
            .SelectMany(m => m.Transactions)
            .OrderByDescending(t => t.Date)
            .Take(8)
            .ToList();

        return new AnalysisResult
        {
            Merchants = merchants,
            TotalTransactionsAnalyzed = outgoing.Count,
            TotalRecurringCharges = merchants.Count,
            TotalGhostSpend = merchants.Where(m => m.Classification == "ghost").Sum(m => m.TotalAmount),
            TotalRegularSpend = merchants.Where(m => m.Classification == "regular").Sum(m => m.TotalAmount),
            RecentTransactions = recentTx,
        };
    }

    private static string NormalizeMerchant(string raw)
    {
        var upper = raw.ToUpperInvariant();
        // Keep only A-Z, Å, Ä, Ö, and spaces
        var stripped = NormRegex.Replace(upper, " ");
        // Collapse whitespace
        while (stripped.Contains("  "))
            stripped = stripped.Replace("  ", " ");
        return stripped.Trim();
    }

    private static string GetDisplayName(IReadOnlyList<Transaction> txList)
    {
        // Most frequent raw description; tie → chronologically earliest
        var freq = txList
            .GroupBy(t => t.Description.Trim())
            .Select(g => new { Name = g.Key, Count = g.Count(), First = g.Min(t => t.Date) })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.First)
            .FirstOrDefault();
        return freq?.Name ?? txList.First().Description;
    }
}
