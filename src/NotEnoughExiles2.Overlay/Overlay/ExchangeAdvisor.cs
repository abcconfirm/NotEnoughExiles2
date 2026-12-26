using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Pricing;

namespace NotEnoughExiles2.Overlay;

/// <summary>One way to pay for the wanted item. <see cref="Total"/> is in whole orbs because the exchange
/// takes no fractions. <see cref="ExtraPct"/> is the added cost over the best option.</summary>
public sealed record ExchangeOption(
    string Currency, double Each, long Total, double TotalEx, bool Live, bool Thin, bool LowStock, double ExtraPct);

/// <summary>Options are sorted best first. Empty options leave only the note.</summary>
public sealed record ExchangeAdvice(string Want, int Quantity, IReadOnlyList<ExchangeOption> Options, string Note);

/// <summary>Finds the cheapest of Divine, Chaos and Exalted for the item selected as "I Want". The game only
/// loads orders for the selected pair, so the others use poe.ninja pair prices until the user selects them.</summary>
public sealed class ExchangeAdvisor
{
    private static readonly TimeSpan LiveAge = TimeSpan.FromMinutes(10);

    private readonly Dictionary<string, (DateTime At, IReadOnlyList<Poe2CurrencyExchange.StockEntry> Orders)> _live = new();
    private string _wantId = "", _haveId = "";

    private static string? Currency(string itemId) => itemId switch
    {
        "Metadata/Items/Currency/CurrencyModValues" => "divine",
        "Metadata/Items/Currency/CurrencyRerollRare" => "chaos",
        "Metadata/Items/Currency/CurrencyAddModToRare" => "exalted",
        _ => null,
    };

    /// <param name="pairs">Null while loading, empty when poe.ninja has no prices for the item.</param>
    public ExchangeAdvice Update(Poe2CurrencyExchange.Book book, IReadOnlyList<PairPrice>? pairs, DateTime now)
    {
        if (book.WantId != _wantId) _live.Clear();
        // Right after a pair change the panel can still hold the previous orders, so wait for a second read.
        var settled = book.WantId == _wantId && book.HaveId == _haveId;
        (_wantId, _haveId) = (book.WantId, book.HaveId);
        if (settled && Currency(book.HaveId) is { } selected)
        {
            var orders = book.Offered.Where(o => o.ListedCount > 0).OrderByDescending(o => o.Ratio).ToList();
            if (orders.Any(o => !o.IsRest)) _live[selected] = (now, orders);
            else _live.Remove(selected);
        }

        var quantity = Math.Max(1, book.WantQty);
        var options = new List<ExchangeOption>();
        // poe.ninja averages past trades. Scale them by how far the live prices are from their own average,
        // or orbs without a live price would look too cheap.
        var scale = (pairs ?? []).Where(p => p is { Rate: > 0, Thin: false } && _live.TryGetValue(p.Currency, out var l) && now - l.At < LiveAge)
            .Select(p => LiveCost(_live[p.Currency].Orders, quantity) / quantity / p.Rate).DefaultIfEmpty(1).Average();
        foreach (var pair in pairs ?? [])
        {
            var live = _live.TryGetValue(pair.Currency, out var seen) && now - seen.At < LiveAge;
            var cost = live ? LiveCost(seen.Orders, quantity) : pair.Rate * scale * quantity;
            if (!double.IsFinite(cost) || cost <= 0) continue;
            var total = (long)Math.Ceiling(cost - 1e-6);
            options.Add(new(pair.Currency, cost / quantity, total, total * pair.Ex, live, !live && pair.Thin,
                live && seen.Orders.Sum(o => (long)o.ListedCount) < quantity, 0));
        }
        options = options.OrderBy(o => o.Thin || o.LowStock).ThenBy(o => o.TotalEx).ToList();
        if (options.Count > 0)
        {
            var best = options[0].TotalEx;
            options = options.ConvertAll(o => o with { ExtraPct = (o.TotalEx / best - 1) * 100 });
        }
        var note = pairs == null ? "Loading prices..." :
            options.Count == 0 ? "No prices for this item." :
            options.All(o => o.Live) ? "" : "~ estimate. Select that orb for its live price.";
        return new(book.WantName, quantity, options, note);
    }

    // shortcut: units beyond the listed rows use the last row's price, the game hides the exact prices of the rest.
    private static double LiveCost(IReadOnlyList<Poe2CurrencyExchange.StockEntry> orders, int quantity)
    {
        double cost = 0, each = 0, left = quantity;
        foreach (var order in orders)
        {
            if (order.IsRest || order.Get <= 0 || order.Give <= 0) continue;
            each = order.Give / (double)order.Get;
            var take = Math.Min(left, order.ListedCount);
            cost += take * each;
            left -= take;
            if (left <= 0) break;
        }
        return cost + left * each;
    }

    public static string Name(string currency) => currency switch
    {
        "divine" => "Divine Orb", "chaos" => "Chaos Orb", _ => "Exalted Orb",
    };
}
