using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Pricing;

internal static class ExchangeAdvisorTests
{
    private const string Divine = "Metadata/Items/Currency/CurrencyModValues";
    private const string Chaos = "Metadata/Items/Currency/CurrencyRerollRare";

    public static void Run(Action<bool, string> check)
    {
        var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        // poe.ninja and live Divine orders for An Audience with the King, 2026-12-26.
        PairPrice[] pairs = [new("divine", 0.5395, 342, false), new("chaos", 14.94, 342 / 24.53, false), new("exalted", 151, 1, false)];
        Poe2CurrencyExchange.StockEntry[] orders = [new(13, 8, 52), new(49, 30, 49), new(0, 0, 2493)];
        Poe2CurrencyExchange.Book Book(int want, string have = Divine, string item = "king", bool empty = false) =>
            new(empty ? [] : orders, [], true, 1, 1, want, item, "An Audience with the King", have);

        // Live 2026-12-26: the game swapped the lists between these two pairs.
        Poe2CurrencyExchange.StockEntry[] divineAsks = [new(49, 30, 49)], divineBids = [new(3, 5, 54)],
            exaltedAsks = [new(1, 200, 8)], exaltedBids = [new(171, 1, 513)];
        const string perDivine = "<<market_ratio>> Market Ratio \n<grey>{1.63} : <grey>{1}", perExalted = "Market Ratio <grey>{1} : <grey>{210}";
        check(Poe2CurrencyExchange.Orient(perDivine, divineAsks, divineBids).Offered == divineAsks, "Sellers in the first list");
        check(Poe2CurrencyExchange.Orient(perExalted, exaltedBids, exaltedAsks).Offered == exaltedAsks, "Sellers in the second list");
        check(Poe2CurrencyExchange.Orient(perExalted, exaltedBids, []).Offered.Count == 0 &&
              Poe2CurrencyExchange.Orient(perExalted, [], exaltedAsks).Offered == exaltedAsks, "One-sided markets");
        check(Poe2CurrencyExchange.Orient("", divineAsks, divineBids).Offered.Count == 0, "No ratio label, no live price");

        var advisor = new ExchangeAdvisor();
        var one = advisor.Update(Book(1), pairs, now);
        check(one.Options.Select(o => o.Currency).SequenceEqual(["exalted", "chaos", "divine"]) &&
              one.Options.Select(o => o.Total).SequenceEqual([151L, 15L, 1L]), "One item compares whole orbs, cheapest first");
        check(one.Options.All(o => !o.Live) && one.Note.Length > 0, "Orders right after a pair change are not trusted");

        var live = advisor.Update(Book(100), pairs, now).Options.Single(o => o.Currency == "divine");
        check(live.Live && live.Total == 62 && !live.LowStock, "Live cost walks the best orders first: 30 + 51 * 8/13, rounded up");
        var estimate = advisor.Update(Book(100), pairs, now).Options.Single(o => o.Currency == "exalted");
        check(!estimate.Live && Math.Abs(estimate.Each / 151 - live.Each / 0.5395) < 1e-9, "Estimates follow the live price level");
        check(advisor.Update(Book(3000), pairs, now).Options[^1] is { Currency: "divine", LowStock: true }, "Too little stock ranks last");

        check(advisor.Update(Book(100, Chaos), pairs, now).Options.Count(o => o.Live) == 1, "The previous orb keeps its live price");
        check(advisor.Update(Book(100, Chaos, empty: true), pairs, now.AddMinutes(11)).Options.All(o => !o.Live), "Live prices expire");
        advisor.Update(Book(100), pairs, now);
        advisor.Update(Book(100), pairs, now);
        check(advisor.Update(Book(100, item: "other"), pairs, now).Options.All(o => !o.Live), "Another item drops live prices");

        check(new ExchangeAdvisor().Update(Book(1), [pairs[0], pairs[2] with { Thin = true }], now).Options[0].Currency == "divine",
            "Rarely traded pairs are not recommended");
        check(new ExchangeAdvisor().Update(Book(0), null, now) is { Quantity: 1, Options.Count: 0, Note: "Loading prices..." } &&
              new ExchangeAdvisor().Update(Book(1), [], now).Note == "No prices for this item.", "Loading and missing prices are explained");
    }
}
