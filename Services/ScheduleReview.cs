using TheRichScript_WinUI.Models;

namespace TheRichScript_WinUI.Services;

internal static class ScheduleReview
{
    // Preview only. The server owns posting, currency conversion and eligibility.
    public static List<string> Describe(IEnumerable<PlannedExpense> plans, IEnumerable<Goal> goals,
        IEnumerable<Asset> accounts, DateTime utcNow)
    {
        var names = accounts.ToDictionary(a => a.Id);
        var rows = new List<string>();
        string Account(string? id) => id != null && names.TryGetValue(id, out var a) ? a.Name : "Unknown account";
        string Amount(double value, string? code) => string.IsNullOrEmpty(code) ? $"{value:N2}" :
            $"{code} {CountryCurrencyData.FormatAmount(value, code)}";

        foreach (var goal in goals)
        {
            if (string.IsNullOrEmpty(goal.SourceAssetId) || goal.RecurringAmount is not > 0 ||
                goal.CurrentAmount >= goal.TargetAmount || string.IsNullOrEmpty(goal.RecurringFrequency)) continue;
            var due = goal.LastFundedAt is DateTime last ? Advance(last.ToUniversalTime(), goal.RecurringFrequency) : utcNow;
            if (due > utcNow) continue;
            var remaining = goal.TargetAmount - goal.CurrentAmount;
            int count = Math.Min(CountDue(due, goal.RecurringFrequency, utcNow),
                                 (int)Math.Min(365, Math.Ceiling(remaining / goal.RecurringAmount.Value)));
            rows.Add($"Goal · {goal.Name}  ({count})\n{Account(goal.SourceAssetId)} · " +
                     Amount(Math.Min(remaining, count * goal.RecurringAmount.Value), goal.Currency));
        }

        foreach (var plan in plans)
        {
            if (!plan.IsRecurring || plan.NextDueDate is not DateTime next || next.ToUniversalTime() > utcNow) continue;
            int count = CountDue(next.ToUniversalTime(), plan.Frequency, utcNow);
            var type = plan.IsTransfer ? "Transfer" : plan.IsIncome ? "Income" : "Subscription";
            var path = Account(plan.AssetId) + (plan.IsTransfer ? $" → {Account(plan.TargetAssetId)}" : "");
            names.TryGetValue(plan.AssetId ?? "", out var asset);
            rows.Add($"{type} · {plan.Name}  ({count})\n{path} · {Amount(plan.Amount * count, asset?.Currency)}");
        }
        return rows;
    }

    private static int CountDue(DateTime next, string? frequency, DateTime now)
    {
        int count = 0;
        while (next <= now && count < 365)
        {
            count++;
            next = Advance(next, frequency);
        }
        return count;
    }

    private static DateTime Advance(DateTime date, string? frequency) => frequency switch
    {
        "DAILY" => date.AddDays(1),
        "WEEKLY" => date.AddDays(7),
        "MONTHLY" => date.AddMonths(1),
        "YEARLY" => date.AddYears(1),
        _ => throw new InvalidOperationException("A due schedule has an unsupported frequency.")
    };
}
