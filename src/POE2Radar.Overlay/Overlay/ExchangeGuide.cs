using POE2Radar.Core.Game;

namespace POE2Radar.Overlay;

public static class ExchangeGuide
{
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
                !reverse && rows.Count == 0, Give: e.Have, Get: e.Want));
        }
        return rows;
    }

    public static string Rate(ExchangeRow row) => $"{row.Get}:{row.Give}";

    public static string Summary(IReadOnlyList<ExchangeRow> sales, IReadOnlyList<ExchangeRow> bids)
    {
        if (sales.Count == 0) return "";
        var best = $"Best {Rate(sales[0])}";
        if (bids.Count == 0) return best;
        var spread = Math.Abs(bids[0].Ratio / sales[0].Ratio - 1) * 100;
        return $"{best}  ·  reverse {Rate(bids[0])}  ·  spread {spread:0.#}%";
    }

    public static string Fill(IReadOnlyList<ExchangeRow> rows, int have)
        => ExchangeArbitrage.FormatFill(ExchangeArbitrage.ComputeFill(rows, have));
}
