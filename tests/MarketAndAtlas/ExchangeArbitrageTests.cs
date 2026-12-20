using System.Globalization;
using POE2Radar.Core.Game;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Pricing;
using Entry = POE2Radar.Core.Game.Poe2CurrencyExchange.StockEntry;

namespace MarketAndAtlas;

internal static class ExchangeArbitrageTests
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private static bool Near(double a, double b, double eps = 1e-9) => Math.Abs(a - b) <= eps;

    public static void Run()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        var fresh = now.AddMinutes(-5);
        var maxAge = TimeSpan.FromMinutes(120);

        var quotes = new Dictionary<string, ExchangeMarketQuote>(StringComparer.OrdinalIgnoreCase)
        {
            ["Chaos Orb"] = new("Chaos Orb", 0.5, "Currency"),
            ["Divine Orb"] = new("Divine Orb", 200, "Currency"),
            ["Exalted Orb"] = new("Exalted Orb", 1, "Currency"),
            ["Have"] = new("Have", 1, "Currency"),
            ["Want"] = new("Want", 0.01, "Currency"),
        };
        ExchangeMarketQuote? Lookup(string name) => quotes.TryGetValue(name, out var quote) ? quote : null;

        // Ladder + whole-lot depth fill fixtures (existing Steam fixture retained).
        var offers = ExchangeGuide.Ladder(new[]
        {
            new Entry(164, 1, 164), new Entry(324, 1, 2592), new Entry(163, 1, 652),
            new Entry(160, 1, 37920), new Entry(157, 1, 15700), new Entry(0, 0, 419371),
        }, false, 8);
        Check(offers.Count == 5 && offers[0].Ratio == 324 && offers[0].Stock == 2592 &&
              offers[1].CumStock == 2756 && offers[0].Recommended && !offers[1].Recommended,
            "Offered ladder retains stock, cumulative depth and recommended flag");
        var fill9 = ExchangeArbitrage.ComputeFill(offers, 9);
        Check(fill9.Status == ExchangeFillStatus.Filled && fill9.SpentHave == 9 && fill9.ReceivedWant == 2756 &&
              fill9.LeftHave == 0 && Near(fill9.EffectiveRate, 2756 / 9.0) && fill9.HasFill,
            "Depth fill consumes two tiers with effective average rate and zero remainder");
        Check(ExchangeArbitrage.FormatFill(fill9) == "Spend 9 → get 2,756" &&
              ExchangeGuide.Fill(offers, 9) == "Spend 9 → get 2,756",
            "Zero-remainder fill formatting");
        var fill1 = ExchangeArbitrage.ComputeFill(offers, 1);
        Check(fill1.Status == ExchangeFillStatus.Filled && fill1.SpentHave == 1 && fill1.ReceivedWant == 324 &&
              ExchangeArbitrage.FormatFill(fill1) == "Spend 1 → get 324",
            "Best-tier whole lot fills exactly");
        Check(ExchangeArbitrage.FormatFill(ExchangeArbitrage.ComputeFill(offers, 0)) == "" &&
              ExchangeArbitrage.ComputeFill(offers, 0).Status == ExchangeFillStatus.Empty,
            "Blank quantity is an empty fill");

        var expensive = ExchangeGuide.Ladder(new[] { new Entry(1, 487, 3) }, false, 8);
        var fillPartial = ExchangeArbitrage.ComputeFill(expensive, 1000);
        Check(fillPartial.Status == ExchangeFillStatus.Partial && fillPartial.SpentHave == 974 &&
              fillPartial.ReceivedWant == 2 && fillPartial.LeftHave == 26 &&
              Near(fillPartial.EffectiveRate, 2 / 974.0) &&
              ExchangeArbitrage.FormatFill(fillPartial) == "Spend 974 → get 2  ·  26 left",
            "Partial fill keeps leftover payment below the next whole lot");
        var fillShortStock = ExchangeArbitrage.ComputeFill(expensive, 2000);
        Check(fillShortStock.Status == ExchangeFillStatus.InsufficientStock && fillShortStock.SpentHave == 1461 &&
              fillShortStock.ReceivedWant == 3 && fillShortStock.LeftHave == 539 &&
              ExchangeArbitrage.FormatFill(fillShortStock) == "Spend 1,461 → get 3  ·  539 left",
            "Insufficient stock caps at listed depth");
        var fillNoLot = ExchangeArbitrage.ComputeFill(expensive, 486);
        Check(fillNoLot.Status == ExchangeFillStatus.NoWholeLot && fillNoLot.SpentHave == 0 &&
              fillNoLot.ReceivedWant == 0 && fillNoLot.LeftHave == 486 &&
              ExchangeArbitrage.FormatFill(fillNoLot) == "No whole lot at the listed rates" &&
              ExchangeGuide.Fill(expensive, 486).StartsWith("No whole lot", StringComparison.Ordinal),
            "Payment below a whole lot produces no fill");
        var oddStock = ExchangeGuide.Ladder(new[] { new Entry(3, 2, 10) }, false, 8);
        var oddFill = ExchangeArbitrage.ComputeFill(oddStock, 7);
        Check(oddFill.Status == ExchangeFillStatus.InsufficientStock && oddFill.SpentHave == 6 &&
              oddFill.ReceivedWant == 9 && oddFill.LeftHave == 1,
            "Remainder stock that cannot form a whole lot is never promised");
        var oddExact = ExchangeArbitrage.ComputeFill(oddStock, 6);
        Check(oddExact.Status == ExchangeFillStatus.Filled && oddExact.LeftHave == 0 && oddExact.ReceivedWant == 9,
            "Whole-lot stock remainder does not block an exact fill");

        // Wanted/reverse side: normalized best-first, empty/one-row safe, never used as executable fill.
        var wanted = ExchangeGuide.Ladder(new[] { new Entry(1, 500, 10), new Entry(1, 450, 20) }, true, 8);
        Check(wanted.Count == 2 && wanted[0].Ratio == 500 && wanted[0].Give == 1 && wanted[0].Get == 500 &&
              !wanted[0].Recommended && wanted[0].CumStock == 10 && wanted[1].CumStock == 30 &&
              wanted[1].Ratio == 450,
            "Reverse ladder normalizes to want:have and sorts best-first");
        Check(ExchangeGuide.Ladder(Array.Empty<Entry>(), true, 8).Count == 0 &&
              ExchangeGuide.Ladder(new[] { new Entry(1, 320, 11) }, true, 8).Single().Ratio == 320,
            "Empty wanted vector and one-row reverse market are supported");
        var offeredRow = ExchangeGuide.Ladder(new[] { new Entry(100, 1, 1000) }, false, 8);
        var wantedHigh = ExchangeGuide.Ladder(new[] { new Entry(1, 500, 10) }, true, 8);
        var ref100 = ExchangeArbitrage.ResolveReference("Have", "Want", Lookup, fresh, now, maxAge);
        Check(ref100.Valid && Near(ref100.Rate, 100), "Synthetic Have/Want reference resolves");
        var reverseAnalysis = ExchangeArbitrage.Analyze(offeredRow, wantedHigh, 10, true, 4, ref100);
        Check(reverseAnalysis.Fill.SpentHave == 10 && reverseAnalysis.Fill.ReceivedWant == 1000 &&
              reverseAnalysis.WantedBestRate == 500 && reverseAnalysis.FillSpreadPct is { } revSpread &&
              Near(revSpread, 0) && !reverseAnalysis.Good && !reverseAnalysis.BestRowGood &&
              !reverseAnalysis.Flags.Contains("GOOD", StringComparison.Ordinal),
            "Reverse orders are reported separately and never executed in the wrong direction");
        var emptyWanted = ExchangeArbitrage.Analyze(offeredRow, Array.Empty<ExchangeRow>(), 1, true, 4, ref100);
        Check(emptyWanted.WantedBestRate == 0 && emptyWanted.WantedDepth == 0 &&
              emptyWanted.Fill.HasFill && double.IsFinite(emptyWanted.Fill.EffectiveRate) &&
              double.IsFinite(emptyWanted.BestSpreadPct ?? 0),
            "Empty wanted side leaves fill and spreads finite");

        // Cross-rate reference: Exalted pivot, inverted quote, missing and stale.
        var chaosToDivine = ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, fresh, now, maxAge);
        Check(chaosToDivine.Valid && chaosToDivine.Status == ExchangeReferenceStatus.Ok &&
              chaosToDivine.HaveEx == 0.5 && chaosToDivine.WantEx == 200 && Near(chaosToDivine.Rate, 0.0025),
            "Cross-rate uses Exalted prices: HAVE Ex / WANT Ex");
        Check(ExchangeArbitrage.FormatRate(chaosToDivine.Rate) == "1:400", "Inverted quote below 1 formats as 1:N");
        var divineToChaos = ExchangeArbitrage.ResolveReference("Divine Orb", "Chaos Orb", Lookup, fresh, now, maxAge);
        Check(divineToChaos.Valid && Near(divineToChaos.Rate, 400) &&
              ExchangeArbitrage.FormatRate(divineToChaos.Rate) == "400:1",
            "Reversed pair inverts the reference rate");

        var missingQuote = ExchangeArbitrage.ResolveReference("Chaos Orb", "Mirror of Kalandra", Lookup, fresh, now, maxAge);
        Check(missingQuote.Status == ExchangeReferenceStatus.Missing && !missingQuote.Valid &&
              missingQuote.Rate == 0 && double.IsFinite(missingQuote.HaveEx) && double.IsFinite(missingQuote.WantEx),
            "Missing price yields no reference");
        Check(ExchangeArbitrage.ResolveReference("", "Divine Orb", Lookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference("Divine Orb", "Divine Orb", Lookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", _ => new ExchangeMarketQuote("Bad", double.NaN, "Currency"), fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing,
            "Blank, same-currency and non-finite quotes yield no reference");
        var staleQuote = ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(-121), now, maxAge);
        Check(staleQuote.Status == ExchangeReferenceStatus.Stale && !staleQuote.Valid &&
              staleQuote.Rate > 0 && ExchangeArbitrage.FormatRate(staleQuote.Rate) == "1:400" && staleQuote.Status != ExchangeReferenceStatus.Ok,
            "Stale pricing is flagged and not a valid reference");
        Check(ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(-120).AddTicks(1), now, maxAge).Valid &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(-120), now, maxAge).Status == ExchangeReferenceStatus.Stale &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(1), now, maxAge).Status == ExchangeReferenceStatus.Stale &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, DateTime.MinValue, now, maxAge).Status == ExchangeReferenceStatus.Stale,
            "Reference freshness boundary matches PriceBook.IsStale (two-hour TTL, future/MinValue stale)");

        // Mismatched quote identity/category is rejected instead of producing a reference.
        ExchangeMarketQuote? MismatchLookup(string name) => name switch
        {
            "Chaos Orb" => new ExchangeMarketQuote("Chaos Orb", 0.5, "Currency"),
            "Divine Orb" => new ExchangeMarketQuote("Wrong Orb", 200, "Currency"),
            _ => null,
        };
        ExchangeMarketQuote? NonCurrencyLookup(string name) => name switch
        {
            "Chaos Orb" => new ExchangeMarketQuote("Chaos Orb", 0.5, "UniqueWeapons"),
            "Divine Orb" => new ExchangeMarketQuote("Divine Orb", 200, "Currency"),
            _ => null,
        };
        Check(ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", MismatchLookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", NonCurrencyLookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing,
            "Mismatched quote name/category yields no reference");

        // Experimental pair-direction inference: only a clear, plausible match picks a direction.
        var inferredForward = ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 400);
        Check(inferredForward.Valid && inferredForward.HaveName == "Divine Orb" && inferredForward.WantName == "Chaos Orb" &&
              Near(inferredForward.Rate, 400),
            "Observed best rate clearly singles out the matching pair direction");
        var inferredReverse = ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 0.0025);
        Check(inferredReverse.Valid && inferredReverse.HaveName == "Chaos Orb" && inferredReverse.WantName == "Divine Orb" &&
              Near(inferredReverse.Rate, 0.0025),
            "Reverse observed rate selects the inverted pair direction");
        Check(!ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 1.0).Valid &&
              !ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 1.2).Valid &&
              !ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 0).Valid &&
              !ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 2.0).Valid &&
              !ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], MismatchLookup, fresh, now, maxAge, 400).Valid &&
              ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, now.AddMinutes(-121), now, maxAge, 400).Status == ExchangeReferenceStatus.Stale,
            "Ambiguous direction, implausible rate match, mismatched or stale quotes yield no valid reference");
        var ambiguousPair = ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 1.0);
        var stalePairOffer = ExchangeGuide.Ladder(new[] { new Entry(400, 1, 400) }, false, 8);
        var stalePairAnalysis = ExchangeArbitrage.Analyze(stalePairOffer, Array.Empty<ExchangeRow>(), 1, true, 4,
            ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, now.AddMinutes(-121), now, maxAge, 400));
        Check(!ambiguousPair.Valid && ambiguousPair.Status == ExchangeReferenceStatus.Missing &&
              stalePairAnalysis.Reference.Status == ExchangeReferenceStatus.Stale &&
              stalePairAnalysis.GainEx is null && stalePairAnalysis.BestSpreadPct is null && stalePairAnalysis.FillSpreadPct is null &&
              !stalePairAnalysis.BestRowGood && !stalePairAnalysis.Good &&
              !ExchangeArbitrage.EvaluateRow(stalePairOffer[0], stalePairAnalysis.Reference, 4).Favorable &&
              stalePairAnalysis.Flags.Contains("stale pricing", StringComparison.Ordinal),
            "Stale or ambiguous pair references emit no gain, spread or favorable marker");

        var offeredAna = ExchangeGuide.Ladder(new[] { new Entry(400, 1, 400) }, false, 8);
        var aMissing = ExchangeArbitrage.Analyze(offeredAna, Array.Empty<ExchangeRow>(), 1, true, 4, missingQuote);
        Check(!aMissing.Reference.Valid && aMissing.BestSpreadPct is null && aMissing.FillSpreadPct is null &&
              aMissing.GainEx is null && !aMissing.BestRowGood && !aMissing.Good &&
              aMissing.BestRateText == "400:1" && aMissing.ReferenceRateText == "—" &&
              aMissing.BestSpreadText == "—" && aMissing.FillSpreadText == "—" && aMissing.GainText == "—" &&
              aMissing.Flags.Contains("no reference", StringComparison.Ordinal),
            "Missing reference exposes no spread/gain and no NaNs");
        var aStale = ExchangeArbitrage.Analyze(offeredAna, Array.Empty<ExchangeRow>(), 1, true, 4, staleQuote);
        Check(!aStale.Reference.Valid && aStale.BestSpreadPct is null && aStale.FillSpreadPct is null &&
              aStale.GainEx is null && !aStale.Good && aStale.Flags.Contains("stale pricing", StringComparison.Ordinal),
            "Stale reference exposes no spread/gain and flags stale pricing");

        // Spread, gain/loss Ex, thresholds and row/effective distinction.
        var gainOffers = ExchangeGuide.Ladder(new[] { new Entry(110, 1, 1100) }, false, 8);
        var aGain = ExchangeArbitrage.Analyze(gainOffers, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(aGain.Fill.Status == ExchangeFillStatus.Filled && aGain.Fill.SpentHave == 10 &&
              aGain.Fill.ReceivedWant == 1100 && aGain.BestRowGood && aGain.Good &&
              aGain.FillSpreadPct is { } gainSpread && Near(gainSpread, 10) &&
              aGain.GainEx is { } gainEx && Near(gainEx, 1) &&
              aGain.FillSpreadText == "+10.0%" && aGain.GainText == "+1 ex" &&
              aGain.Flags.StartsWith("GOOD", StringComparison.Ordinal) &&
              aGain.Flags.Contains("whole fill", StringComparison.Ordinal),
            "Favorable lot gains Ex above reference and passes min spread");
        var lossOffers = ExchangeGuide.Ladder(new[] { new Entry(90, 1, 900) }, false, 8);
        var aLoss = ExchangeArbitrage.Analyze(lossOffers, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(!aLoss.BestRowGood && !aLoss.Good && aLoss.FillSpreadPct is { } lossSpread && Near(lossSpread, -10) &&
              aLoss.GainEx is { } lossEx && Near(lossEx, -1) && aLoss.GainText == "-1 ex" &&
              aLoss.Flags.Contains("below market", StringComparison.Ordinal),
            "Below-market lot reports loss Ex and no good flag");

        var edgeOffers = ExchangeGuide.Ladder(new[] { new Entry(104, 1, 1040) }, false, 8);
        var aEdge = ExchangeArbitrage.Analyze(edgeOffers, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(aEdge.Good && aEdge.BestRowGood && aEdge.FillSpreadPct is { } edgeSpread && Near(edgeSpread, 4) &&
              ExchangeArbitrage.Analyze(edgeOffers, Array.Empty<ExchangeRow>(), 10, true, 3.5, ref100).Good &&
              !ExchangeArbitrage.Analyze(edgeOffers, Array.Empty<ExchangeRow>(), 10, true, 4.5, ref100).Good,
            "Good flag follows configurable min spread threshold");
        var mixed = ExchangeGuide.Ladder(new[] { new Entry(110, 1, 110), new Entry(101, 1, 909) }, false, 8);
        var aMixed = ExchangeArbitrage.Analyze(mixed, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(aMixed.BestRowGood && !aMixed.Good && aMixed.FillSpreadPct is { } mixedSpread && Near(mixedSpread, 1.9) &&
              aMixed.Fill.ReceivedWant == 1019 && aMixed.Fill.SpentHave == 10 &&
              aMixed.Flags.StartsWith("best row favorable", StringComparison.Ordinal),
            "Effective average over depth can miss threshold while best row passes");
        Check(ExchangeArbitrage.Analyze(mixed, Array.Empty<ExchangeRow>(), 10, true, 1, ref100).Good &&
              !ExchangeArbitrage.Analyze(mixed, Array.Empty<ExchangeRow>(), 10, true, 2.5, ref100).Good,
            "Configurable threshold filters the mixed-depth lot average");
        var v4 = ExchangeArbitrage.EvaluateRow(mixed[0], ref100, 4);
        var v11 = ExchangeArbitrage.EvaluateRow(mixed[0], ref100, 11);
        var v2 = ExchangeArbitrage.EvaluateRow(mixed[1], ref100, 2);
        Check(v4.Favorable && v4.SpreadPct is { } s4 && Near(s4, 10) &&
              !v11.Favorable && v11.SpreadPct is { } s11 && Near(s11, 10) &&
              !v2.Favorable && v2.SpreadPct is { } s2 && Near(s2, 1.0),
            "Per-visible-row spread and favorable flag respect threshold");

        // Inverted quotes (rate < 1) with gain/loss in Ex and zero remainder.
        var invertedOffers = ExchangeGuide.Ladder(new[] { new Entry(13, 5000, 13) }, false, 8);
        var invertedRef = ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, fresh, now, maxAge);
        var aInverted = ExchangeArbitrage.Analyze(invertedOffers, Array.Empty<ExchangeRow>(), 5000, true, 3.5, invertedRef);
        Check(invertedOffers[0].Ratio < 1 && aInverted.Fill.Status == ExchangeFillStatus.Filled &&
              aInverted.Fill.SpentHave == 5000 && aInverted.Fill.ReceivedWant == 13 &&
              aInverted.Fill.LeftHave == 0 && aInverted.Good && aInverted.FillSpreadPct is { } invSpread && Near(invSpread, 4) &&
              aInverted.GainEx is { } invGain && Near(invGain, 100) && aInverted.GainText == "+100 ex" &&
              ExchangeArbitrage.FormatFill(aInverted.Fill) == "Spend 5,000 → get 13" &&
              ExchangeArbitrage.FormatRate(invertedOffers[0].Ratio) == "1:384.62",
            "Inverted quote below 1 fills whole lots and converts Ex gain correctly");

        // Pair-name discovery from panel text uses only recognized PriceBook names.
        var found = ExchangeArbitrage.FindCurrencyNames(new[]
        {
            "Currency Exchange", "I Want: Divine Orb", "I Have: Chaos Orb", "Market Ratio", "324:1",
        }, Lookup);
        Check(found.Count == 2 && found.Contains("Divine Orb") && found.Contains("Chaos Orb"),
            "Panel text resolves exactly the two priced currency names");
        Check(ExchangeArbitrage.MatchCurrencyName("I Have: Chaos Orb", Lookup) == "Chaos Orb" &&
              ExchangeArbitrage.MatchCurrencyName("Market Ratio", Lookup) == null,
            "Panel text matcher ignores non-currency labels");

        // Shared-league PriceBook cache integration (offline temp file; no network).
        var cache = Path.GetTempFileName();
        try
        {
            File.WriteAllText(cache, """
                {"Version":3,"League":"Synthetic","FetchedUtc":"2026-12-20T11:55:00Z","ExPerDivine":200,"ExPerChaos":0.5,"ByName":{"Chaos Orb":{"Name":"Chaos Orb","Exalted":0.5,"Quantity":100,"Category":"Currency"},"Divine Orb":{"Name":"Divine Orb","Exalted":200,"Quantity":50,"Category":"Currency"},"Exalted Orb":{"Name":"Exalted Orb","Exalted":1,"Quantity":1000,"Category":"Currency"}},"ByArt":{}}
                """);
            var clock = now;
            var pb = new PriceBook(cache, "Synthetic", () => clock);
            Check(pb.IsLoaded && pb.League == "Synthetic" && pb.LastFetchUtc == new DateTime(2026, 12, 20, 11, 55, 0, DateTimeKind.Utc),
                "Shared-league PriceBook fixture loads");
            ExchangeMarketQuote? PbQuote(string name) => pb.TryByName(name) is { } p &&
                string.Equals(p.Category, "Currency", StringComparison.OrdinalIgnoreCase) && p.Exalted > 0
                ? new ExchangeMarketQuote(p.Name, p.Exalted, p.Category) : null;
            var refPb = ExchangeArbitrage.ResolveReference("Exalted Orb", "Chaos Orb", PbQuote,
                pb.LastFetchUtc, now, maxAge);
            Check(refPb.Valid && Near(refPb.Rate, 2), "PriceBook Exalted/Chaos cross-rate via Exalted pivot");
            var stalePb = ExchangeArbitrage.ResolveReference("Exalted Orb", "Chaos Orb", PbQuote,
                pb.LastFetchUtc, now.AddMinutes(120), maxAge);
            Check(stalePb.Status == ExchangeReferenceStatus.Stale && !stalePb.Valid,
                "Old PriceBook fetch becomes a stale reference");
            var pbMaxAge = TimeSpan.FromMinutes(pb.RefreshIntervalMinutes);
            var expiry = pb.LastFetchUtc.Add(pbMaxAge);
            Check(pb.RefreshIntervalMinutes == 120 && pbMaxAge == TimeSpan.FromHours(2) && !pb.IsStale &&
                  !ExchangeArbitrage.IsStale(pb.LastFetchUtc, clock, pbMaxAge),
                "Exchange freshness uses the PriceBook two-hour refresh interval (not twice it)");
            clock = expiry.AddTicks(-1);
            Check(!pb.IsStale && !ExchangeArbitrage.IsStale(pb.LastFetchUtc, clock, pbMaxAge),
                "Exchange and PriceBook stay fresh just before the two-hour expiry");
            clock = expiry;
            Check(pb.IsStale && ExchangeArbitrage.IsStale(pb.LastFetchUtc, clock, pbMaxAge),
                "Exchange and PriceBook both mark stale at the two-hour expiry");
            var wrongLeague = new PriceBook(cache, "Other");
            Check(!wrongLeague.IsLoaded, "Different shared pricing league cache is not reused");
        }
        finally { File.Delete(cache); }

        // Experimental feature defaults and formatting/rounding fixtures.
        var cfg = new CurrencyExchangeSettings();
        Check(cfg.Enabled && !cfg.ArbitrageEnabled && cfg.MinSpreadPct is >= 3 and <= 5,
            "Cross-rate helper is experimental/off by default with 3-5% spread default");
        Check(ExchangeArbitrage.FormatPct(null) == "—" && ExchangeArbitrage.FormatPct(double.NaN) == "—" &&
              ExchangeArbitrage.FormatPct(4.04) == "+4.0%" && ExchangeArbitrage.FormatPct(-4.06) == "-4.1%" &&
              ExchangeArbitrage.FormatPct(0.04) == "0%",
            "Spread percentage formatting and rounding");
        Check(ExchangeArbitrage.FormatEx(null) == "—" && ExchangeArbitrage.FormatEx(double.PositiveInfinity) == "—" &&
              ExchangeArbitrage.FormatEx(1.234) == "+1.23 ex" && ExchangeArbitrage.FormatEx(-1.236) == "-1.24 ex" &&
              ExchangeArbitrage.FormatEx(0.004) == "0 ex" && ExchangeArbitrage.FormatEx(-0.004) == "0 ex",
            "Gain/loss Ex formatting and rounding");
        Check(ExchangeArbitrage.FormatRate(0) == "—" && ExchangeArbitrage.FormatRate(double.NaN) == "—" &&
              ExchangeArbitrage.FormatRate(double.PositiveInfinity) == "—" &&
              ExchangeArbitrage.FormatRate(324) == "324:1" && ExchangeArbitrage.FormatRate(0.01) == "1:100",
            "Rate formatting handles zero/non-finite and inverted quotes");
        Check(ExchangeAnalysis.CaveatText.Contains("fees", StringComparison.OrdinalIgnoreCase) &&
              ExchangeAnalysis.CaveatText.Contains("stale pricing", StringComparison.OrdinalIgnoreCase),
            "Analysis caveat mentions fees/gold and stale pricing");
    }
}
