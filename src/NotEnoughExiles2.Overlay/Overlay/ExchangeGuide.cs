using NotEnoughExiles2.Core.Game;

namespace NotEnoughExiles2.Overlay;

/// <summary>One recent neutral exchange observation (no direction guess, no profit estimate) for the web history.</summary>
public sealed record ExchangeHistoryEntry(
    DateTime AtUtc, int HaveQty, string FillText, ExchangeFillStatus FillStatus,
    double BestRate, long BestStock, long OfferedDepth, double WantedBestRate, long WantedDepth)
{
    public string BestRateText => ExchangeArbitrage.FormatRate(BestRate);
    public string WantedBestRateText => ExchangeArbitrage.FormatRate(WantedBestRate);
}

public static class ExchangeGuide
{
    public const int HistoryLimit = 8;

    // Normalize both sides to the game's left:right (want:have) convention, best (highest) first.
    public static List<ExchangeRow> Ladder(IReadOnlyList<Poe2CurrencyExchange.StockEntry> entries, bool reverse, int limit)
    {
        var rows = new List<ExchangeRow>();
        long cumulative = 0;
        var priced = entries.Where(e => e.Get > 0 && e.Give > 0 && e.ListedCount > 0)
            .Select(e =>
            {
                var (want, have) = reverse ? (e.Give, e.Get) : (e.Get, e.Give);
                return (Want: want, Have: have, Stock: e.ListedCount);
            })
            .OrderByDescending(e => (double)e.Want / e.Have)
            .Take(Math.Clamp(limit, 1, 64));
        foreach (var e in priced)
        {
            cumulative += e.Stock;
            rows.Add(new ExchangeRow((double)e.Want / e.Have, e.Stock, cumulative,
                Top: !reverse && rows.Count == 0, Give: e.Have, Get: e.Want));
        }
        return rows;
    }

    /// <summary>Display rows only: the ladder/fill math keeps using the untrimmed rows.</summary>
    public static List<ExchangeRow> Visible(IReadOnlyList<ExchangeRow> rows, int limit)
        => rows.Take(Math.Clamp(limit, 1, 64)).ToList();

    public static string Rate(ExchangeRow row) => $"{row.Get}:{row.Give}";

    public static string Summary(IReadOnlyList<ExchangeRow> sales, IReadOnlyList<ExchangeRow> bids)
    {
        if (sales.Count == 0) return "";
        var best = $"Best {Rate(sales[0])}";
        if (bids.Count == 0) return best;
        return $"{best}  ·  reverse {Rate(bids[0])} (ref)";
    }

    public static string Fill(IReadOnlyList<ExchangeRow> rows, int have)
        => ExchangeArbitrage.FormatFill(ExchangeArbitrage.ComputeFill(rows, have));

    /// <summary>Append/update the bounded recent history when the actionable snapshot changes.</summary>
    public static IReadOnlyList<ExchangeHistoryEntry> Remember(
        IReadOnlyList<ExchangeHistoryEntry>? history, ExchangeHistoryEntry entry)
    {
        history ??= Array.Empty<ExchangeHistoryEntry>();
        if (history.Count > 0)
        {
            var last = history[^1];
            if (last.HaveQty == entry.HaveQty && last.FillStatus == entry.FillStatus &&
                string.Equals(last.FillText, entry.FillText, StringComparison.Ordinal) &&
                last.BestRate == entry.BestRate && last.WantedBestRate == entry.WantedBestRate)
            {
                if (last.BestStock == entry.BestStock && last.OfferedDepth == entry.OfferedDepth &&
                    last.WantedDepth == entry.WantedDepth)
                    return history;
                var updated = new List<ExchangeHistoryEntry>(history) { [history.Count - 1] = entry };
                return updated;
            }
        }
        var next = new List<ExchangeHistoryEntry>(Math.Min(history.Count + 1, HistoryLimit));
        var skip = Math.Max(0, history.Count - (HistoryLimit - 1));
        for (var i = skip; i < history.Count; i++) next.Add(history[i]);
        next.Add(entry);
        return next;
    }
}
