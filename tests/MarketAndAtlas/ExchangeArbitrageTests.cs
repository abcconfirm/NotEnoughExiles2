using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Pricing;
using Entry = NotEnoughExiles2.Core.Game.Poe2CurrencyExchange.StockEntry;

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
            ["Reciprocal A"] = new("Reciprocal A", 1.2, "Currency"),
            ["Reciprocal B"] = new("Reciprocal B", 1.0, "Currency"),
        };
        ExchangeMarketQuote? Lookup(string name) => quotes.TryGetValue(name, out var quote) ? quote : null;

        // Neutral ladder + whole-lot depth fill fixtures.
        var offers = ExchangeGuide.Ladder(new[]
        {
            new Entry(164, 1, 164), new Entry(324, 1, 2592), new Entry(163, 1, 652),
            new Entry(160, 1, 37920), new Entry(157, 1, 15700), new Entry(0, 0, 419371),
        }, false, 8);
        Check(offers.Count == 5 && offers[0].Ratio == 324 && offers[0].Stock == 2592 &&
              offers[1].CumStock == 2756 && offers[0].Top && !offers[1].Top,
            "Offered ladder retains stock, cumulative depth and top-row flag");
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
            "Partial stock fill keeps leftover payment below the next whole lot");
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

        // Row limits cap displayed rows only: fill/depth still use the full ladder.
        var tiered = ExchangeGuide.Ladder(new[]
        {
            new Entry(10, 1, 100), new Entry(9, 1, 90), new Entry(8, 1, 80),
        }, false, 64);
        var visibleOne = ExchangeGuide.Visible(tiered, 1);
        Check(tiered.Count == 3 && visibleOne.Count == 1 && visibleOne[0].CumStock == 100 &&
              ExchangeGuide.Visible(tiered, 0).Count == 1 && ExchangeGuide.Ladder(Array.Empty<Entry>(), false, 0).Count == 0,
            "Display row limit is clamped and never empties a priced ladder");
        var manyTiers = Enumerable.Range(101, 70)
            .Select(i => new Entry(i, 1, i * 2)).ToArray();
        Check(ExchangeGuide.Ladder(manyTiers, false, 500).Count == 64,
            "Ladder cap clamps oversized limits to 64 tiers");
        var fullDepth = ExchangeArbitrage.Analyze(tiered, Array.Empty<ExchangeRow>(), 25, false, 4, ExchangeReference.Disabled);
        var visibleDepth = ExchangeArbitrage.Analyze(visibleOne, Array.Empty<ExchangeRow>(), 25, false, 4, ExchangeReference.Disabled);
        Check(fullDepth.Fill.Status == ExchangeFillStatus.Filled && fullDepth.Fill.SpentHave == 25 &&
              fullDepth.Fill.ReceivedWant == 230 && fullDepth.OfferedDepth == 270 &&
              visibleDepth.Fill.ReceivedWant == 100 && visibleDepth.OfferedDepth == 100,
            "Row cap does not reduce whole-lot fill or total depth used by the card");

        // Reverse/wanted side: normalized best-first, empty/one-row safe, never executable or fill input.
        var wanted = ExchangeGuide.Ladder(new[] { new Entry(1, 500, 10), new Entry(1, 450, 20) }, true, 8);
        Check(wanted.Count == 2 && wanted[0].Ratio == 500 && wanted[0].Give == 1 && wanted[0].Get == 500 &&
              !wanted[0].Top && wanted[0].CumStock == 10 && wanted[1].CumStock == 30 &&
              wanted[1].Ratio == 450,
            "Reverse ladder normalizes to want:have and sorts best-first");
        Check(ExchangeGuide.Ladder(Array.Empty<Entry>(), true, 8).Count == 0 &&
              ExchangeGuide.Ladder(new[] { new Entry(1, 320, 11) }, true, 8).Single().Ratio == 320,
            "Empty wanted vector and one-row reverse market are supported");
        var offeredRow = ExchangeGuide.Ladder(new[] { new Entry(100, 1, 1000) }, false, 8);
        var wantedHigh = ExchangeGuide.Ladder(new[] { new Entry(1, 500, 10) }, true, 8);
        var ref100 = ExchangeArbitrage.ResolveReference("Have", "Want", Lookup, fresh, now, maxAge);
        Check(ref100.Valid && Near(ref100.Rate, 100), "Synthetic explicit Have/Want reference resolves");
        var reverseAnalysis = ExchangeArbitrage.Analyze(offeredRow, wantedHigh, 10, false, 4, ExchangeReference.Disabled);
        Check(reverseAnalysis.Fill.SpentHave == 10 && reverseAnalysis.Fill.ReceivedWant == 1000 &&
              reverseAnalysis.WantedBestRate == 500 && reverseAnalysis.WantedDepth == 10 &&
              reverseAnalysis.BestSpreadPct is null && reverseAnalysis.FillSpreadPct is null &&
              !reverseAnalysis.BestRowGood && !reverseAnalysis.Good &&
              !reverseAnalysis.Flags.Contains("GOOD", StringComparison.Ordinal) &&
              !reverseAnalysis.Flags.Contains("gain", StringComparison.OrdinalIgnoreCase),
            "Reverse orders are reported separately and never executed or annotated");
        var emptyWanted = ExchangeArbitrage.Analyze(offeredRow, Array.Empty<ExchangeRow>(), 1, false, 4, ExchangeReference.Disabled);
        Check(emptyWanted.WantedBestRate == 0 && emptyWanted.WantedDepth == 0 &&
              emptyWanted.Fill.HasFill && double.IsFinite(emptyWanted.Fill.EffectiveRate),
            "Empty wanted side leaves fill finite");

        // Neutral summary: reverse is marked reference-only; gross spread/gain is not advertised.
        Check(ExchangeGuide.Summary(offers, Array.Empty<ExchangeRow>()) == "Best 324:1",
            "One-sided summary shows best offered rate only");
        var twoSidedSummary = ExchangeGuide.Summary(offers, wantedHigh);
        Check(twoSidedSummary == "Best 324:1  ·  reverse 500:1 (ref)" &&
              !twoSidedSummary.Contains("spread", StringComparison.OrdinalIgnoreCase) &&
              !twoSidedSummary.Contains("gain", StringComparison.OrdinalIgnoreCase) &&
              !twoSidedSummary.Contains("profit", StringComparison.OrdinalIgnoreCase),
            "Two-sided summary labels reverse as reference only and shows no spread/gain/profit");

        // Swapped pairs and explicit order: no rate-proximity orientation guessing.
        var chaosToDivine = ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, fresh, now, maxAge);
        Check(chaosToDivine.Valid && chaosToDivine.Status == ExchangeReferenceStatus.Ok &&
              chaosToDivine.HaveName == "Chaos Orb" && chaosToDivine.WantName == "Divine Orb" &&
              chaosToDivine.HaveEx == 0.5 && chaosToDivine.WantEx == 200 && Near(chaosToDivine.Rate, 0.0025),
            "Cross-rate uses Exalted prices: HAVE Ex / WANT Ex");
        Check(ExchangeArbitrage.FormatRate(chaosToDivine.Rate) == "1:400", "Inverted quote below 1 formats as 1:N");
        var divineToChaos = ExchangeArbitrage.ResolveReference("Divine Orb", "Chaos Orb", Lookup, fresh, now, maxAge);
        Check(divineToChaos.Valid && Near(divineToChaos.Rate, 400) &&
              ExchangeArbitrage.FormatRate(divineToChaos.Rate) == "400:1",
            "Swapped pair order inverts the explicit reference rate");
        var forwardGuess = ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 400);
        var reverseGuess = ExchangeArbitrage.ResolvePair(["Chaos Orb", "Divine Orb"], Lookup, fresh, now, maxAge, 0.0025);
        Check(!forwardGuess.Valid && !reverseGuess.Valid && forwardGuess.Status == ExchangeReferenceStatus.Missing,
            "Unordered names plus observed rate never pick a direction");
        var swappedOffers = ExchangeGuide.Ladder(new[] { new Entry(400, 1, 400) }, false, 8);
        var swappedNeutral = ExchangeArbitrage.Analyze(swappedOffers, Array.Empty<ExchangeRow>(), 1, true, 4,
            ExchangeReference.Disabled, "Chaos Orb", "Divine Orb");
        Check(swappedNeutral.Reference.Status == ExchangeReferenceStatus.Disabled && !swappedNeutral.Reference.Valid &&
              swappedNeutral.BestSpreadPct is null && swappedNeutral.FillSpreadPct is null &&
              !swappedNeutral.BestRowGood && !swappedNeutral.Good &&
              swappedNeutral.Flags == "whole fill",
            "Swapped-pair names without structural order produce no spread or favorable signal");

        // Reciprocal / near-1:1 quotes resolve only in supplied order; observed rate proximity is inert.
        var reciprocalForward = ExchangeArbitrage.ResolveReference("Reciprocal A", "Reciprocal B", Lookup, fresh, now, maxAge);
        var reciprocalBack = ExchangeArbitrage.ResolveReference("Reciprocal B", "Reciprocal A", Lookup, fresh, now, maxAge);
        Check(reciprocalForward.Valid && Near(reciprocalForward.Rate, 1.2) &&
              reciprocalBack.Valid && Near(reciprocalBack.Rate, 1 / 1.2) &&
              ExchangeArbitrage.FormatRate(reciprocalForward.Rate) == "1.2:1" &&
              ExchangeArbitrage.FormatRate(reciprocalBack.Rate) == "1:1.2",
            "Reciprocal/near-1:1 quotes preserve explicit order without auto-swapping");
        var oneToOneOffers = ExchangeGuide.Ladder(new[] { new Entry(1, 1, 100) }, false, 8);
        var oneToOne = ExchangeArbitrage.Analyze(oneToOneOffers, Array.Empty<ExchangeRow>(), 1, true, 4,
            ExchangeReference.Disabled, "Reciprocal A", "Reciprocal B", "Reciprocal A ↔ Reciprocal B");
        Check(oneToOne.Fill.Status == ExchangeFillStatus.Filled && oneToOne.BestRate == 1 && oneToOne.BestSpreadPct is null &&
              oneToOne.FillSpreadPct is null && !oneToOne.BestRowGood && !oneToOne.Good &&
              oneToOne.Flags == "whole fill" && !ExchangeArbitrage.ResolvePair(
                  ["Reciprocal A", "Reciprocal B"], Lookup, fresh, now, maxAge, 1.0).Valid,
            "Near-1:1 observed rate yields neutral fill only and no guessed direction");

        // Missing, ambiguous, duplicate, mismatched and non-currency quotes fail closed.
        var missingQuote = ExchangeArbitrage.ResolveReference("Chaos Orb", "Mirror of Kalandra", Lookup, fresh, now, maxAge);
        Check(missingQuote.Status == ExchangeReferenceStatus.Missing && !missingQuote.Valid &&
              missingQuote.Rate == 0 && double.IsFinite(missingQuote.HaveEx) && double.IsFinite(missingQuote.WantEx),
            "Missing price yields no reference");
        ExchangeMarketQuote? DuplicateNameLookup(string name) => name switch
        {
            "Chaos Orb" => new ExchangeMarketQuote("Chaos Orb", 0.5, "Currency"),
            "Divine Orb" => new ExchangeMarketQuote("Chaos Orb", 200, "Currency"),
            _ => null,
        };
        Check(ExchangeArbitrage.ResolveReference("", "Divine Orb", Lookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference("Divine Orb", " divined orb ", Lookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Chaos Orb", Lookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", DuplicateNameLookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", _ => new ExchangeMarketQuote("Bad", double.NaN, "Currency"), fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              ExchangeArbitrage.ResolveReference(null, null, Lookup, fresh, now, maxAge).Status == ExchangeReferenceStatus.Missing &&
              !ExchangeArbitrage.ResolvePair(["Chaos Orb", "Chaos Orb"], Lookup, fresh, now, maxAge, 400).Valid &&
              !ExchangeArbitrage.ResolvePair(["Chaos Orb"], Lookup, fresh, now, maxAge, 400).Valid &&
              !ExchangeArbitrage.ResolvePair(null, Lookup, fresh, now, maxAge, 400).Valid,
            "Blank, same/ambiguous/duplicate names and invalid quotes yield no reference");

        // Explicit mismatched quote identity/category is rejected instead of producing a reference.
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

        // Freshness boundary matches PriceBook.IsStale (two-hour TTL, future/MinValue stale).
        var staleQuote = ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(-121), now, maxAge);
        Check(staleQuote.Status == ExchangeReferenceStatus.Stale && !staleQuote.Valid &&
              staleQuote.Rate > 0 && ExchangeArbitrage.FormatRate(staleQuote.Rate) == "1:400" &&
              staleQuote.Status != ExchangeReferenceStatus.Ok,
            "Stale pricing is flagged and not a valid reference");
        Check(ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(-120).AddTicks(1), now, maxAge).Valid &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(-120), now, maxAge).Status == ExchangeReferenceStatus.Stale &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, now.AddMinutes(1), now, maxAge).Status == ExchangeReferenceStatus.Stale &&
              ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, DateTime.MinValue, now, maxAge).Status == ExchangeReferenceStatus.Stale,
            "Reference freshness boundary rejects the two-hour mark and future/MinValue stamps");

        // Low-confidence PriceBook quotes are invalid and never produce spreads/favorable signals.
        ExchangeMarketQuote? ThinLookup(string name) => name switch
        {
            "Chaos Orb" => new ExchangeMarketQuote("Chaos Orb", 0.5, "Currency", LowConfidence: true),
            "Divine Orb" => new ExchangeMarketQuote("Divine Orb", 200, "Currency"),
            _ => null,
        };
        var thinRef = ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", ThinLookup, fresh, now, maxAge);
        Check(thinRef.Status == ExchangeReferenceStatus.LowConfidence && !thinRef.Valid && thinRef.Rate > 0,
            "Low-confidence quote yields an invalid reference with its own status");
        var offeredAna = ExchangeGuide.Ladder(new[] { new Entry(400, 1, 400) }, false, 8);
        var aMissing = ExchangeArbitrage.Analyze(offeredAna, Array.Empty<ExchangeRow>(), 1, true, 4, missingQuote);
        Check(!aMissing.Reference.Valid && aMissing.BestSpreadPct is null && aMissing.FillSpreadPct is null &&
              !aMissing.BestRowGood && !aMissing.Good &&
              aMissing.BestRateText == "400:1" && aMissing.ReferenceRateText == "—" &&
              aMissing.BestSpreadText == "—" && aMissing.FillSpreadText == "—" &&
              aMissing.Flags == "no reference · whole fill" &&
              !aMissing.Flags.Contains("GOOD", StringComparison.Ordinal) &&
              !aMissing.Flags.Contains("gain", StringComparison.OrdinalIgnoreCase),
            "Missing reference exposes no spread/gain and no favorable signal");
        var aStale = ExchangeArbitrage.Analyze(offeredAna, Array.Empty<ExchangeRow>(), 1, true, 4, staleQuote);
        Check(!aStale.Reference.Valid && aStale.BestSpreadPct is null && aStale.FillSpreadPct is null &&
              !aStale.BestRowGood && !aStale.Good && aStale.Flags == "stale pricing · whole fill",
            "Stale reference exposes no spread and no favorable signal");
        var aThin = ExchangeArbitrage.Analyze(offeredAna, Array.Empty<ExchangeRow>(), 1, true, 4, thinRef);
        Check(!aThin.Reference.Valid && aThin.BestSpreadPct is null && aThin.FillSpreadPct is null &&
              !aThin.BestRowGood && !aThin.Good && aThin.Flags == "low-confidence pricing · whole fill" &&
              !ExchangeArbitrage.EvaluateRow(offeredAna[0], thinRef, 4).Favorable &&
              ExchangeArbitrage.EvaluateRow(offeredAna[0], thinRef, 4).SpreadPct is null &&
              !ExchangeArbitrage.EvaluateRow(offeredAna[0], staleQuote, 4).Favorable &&
              !ExchangeArbitrage.EvaluateRow(offeredAna[0], missingQuote, 4).Favorable,
            "Low-confidence/stale/missing references expose no favorable signal or spread");

        // Guarded explicit-reference gross spread (not net gain/profit; fees/gold excluded).
        var gainOffers = ExchangeGuide.Ladder(new[] { new Entry(110, 1, 1100) }, false, 8);
        var aGain = ExchangeArbitrage.Analyze(gainOffers, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(aGain.Fill.Status == ExchangeFillStatus.Filled && aGain.Fill.SpentHave == 10 &&
              aGain.Fill.ReceivedWant == 1100 && aGain.BestRowGood && aGain.Good &&
              aGain.FillSpreadPct is { } gainSpread && Near(gainSpread, 10) &&
              aGain.BestSpreadPct is { } bestGainSpread && Near(bestGainSpread, 10) &&
              aGain.FillSpreadText == "+10.0%" &&
              aGain.Flags == "gross spread +10.0% · whole fill" &&
              !aGain.Flags.Contains("GOOD", StringComparison.Ordinal) &&
              !aGain.Flags.Contains("gain", StringComparison.OrdinalIgnoreCase) &&
              !aGain.Flags.Contains("profit", StringComparison.OrdinalIgnoreCase),
            "Explicit reference yields gross spread threshold only, never net gain/profit");
        var lossOffers = ExchangeGuide.Ladder(new[] { new Entry(90, 1, 900) }, false, 8);
        var aLoss = ExchangeArbitrage.Analyze(lossOffers, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(!aLoss.BestRowGood && !aLoss.Good && aLoss.FillSpreadPct is { } lossSpread && Near(lossSpread, -10) &&
              aLoss.Flags == "gross spread -10.0% · whole fill",
            "Below-reference lot reports negative gross spread and no favorable signal");
        var edgeOffers = ExchangeGuide.Ladder(new[] { new Entry(104, 1, 1040) }, false, 8);
        var aEdge = ExchangeArbitrage.Analyze(edgeOffers, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(aEdge.Good && aEdge.BestRowGood && aEdge.FillSpreadPct is { } edgeSpread && Near(edgeSpread, 4) &&
              ExchangeArbitrage.Analyze(edgeOffers, Array.Empty<ExchangeRow>(), 10, true, 3.5, ref100).Good &&
              !ExchangeArbitrage.Analyze(edgeOffers, Array.Empty<ExchangeRow>(), 10, true, 4.5, ref100).Good,
            "Guarded explicit-reference threshold remains configurable");
        var mixed = ExchangeGuide.Ladder(new[] { new Entry(110, 1, 110), new Entry(101, 1, 909) }, false, 8);
        var aMixed = ExchangeArbitrage.Analyze(mixed, Array.Empty<ExchangeRow>(), 10, true, 4, ref100);
        Check(aMixed.BestRowGood && !aMixed.Good && aMixed.FillSpreadPct is { } mixedSpread && Near(mixedSpread, 1.9) &&
              aMixed.Fill.ReceivedWant == 1019 && aMixed.Fill.SpentHave == 10 &&
              aMixed.Flags == "gross spread +1.9% · whole fill",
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
            "Per-row gross spread and threshold flag respect explicit reference");

        // Inverted quotes (rate < 1) fill whole lots with zero remainder and gross spread.
        var invertedOffers = ExchangeGuide.Ladder(new[] { new Entry(13, 5000, 13) }, false, 8);
        var invertedRef = ExchangeArbitrage.ResolveReference("Chaos Orb", "Divine Orb", Lookup, fresh, now, maxAge);
        var aInverted = ExchangeArbitrage.Analyze(invertedOffers, Array.Empty<ExchangeRow>(), 5000, true, 3.5, invertedRef);
        Check(invertedOffers[0].Ratio < 1 && aInverted.Fill.Status == ExchangeFillStatus.Filled &&
              aInverted.Fill.SpentHave == 5000 && aInverted.Fill.ReceivedWant == 13 &&
              aInverted.Fill.LeftHave == 0 && aInverted.Good && aInverted.FillSpreadPct is { } invSpread && Near(invSpread, 4) &&
              ExchangeArbitrage.FormatFill(aInverted.Fill) == "Spend 5,000 → get 13" &&
              ExchangeArbitrage.FormatRate(invertedOffers[0].Ratio) == "1:384.62" &&
              aInverted.Flags == "gross spread +4.0% · whole fill",
            "Inverted quote below 1 fills whole lots and reports gross spread");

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
            var thinPb = new PriceResult("Exalted Orb", 1, 1, "Currency");
            Check(thinPb.LowConfidence(2), "PriceBook low-volume row is detected");
            Check(!ExchangeArbitrage.ResolveReference("Exalted Orb", "Chaos Orb",
                    name => name == "Exalted Orb" ? new ExchangeMarketQuote("Exalted Orb", 1, "Currency", thinPb.LowConfidence(2)) : PbQuote(name),
                    pb.LastFetchUtc, now, maxAge).Valid,
                "Low-confidence PriceBook row never produces a usable reference");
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

        // History helper: dedupe consecutive observations, update depth, cap at 8.
        var history = ExchangeGuide.Remember(Array.Empty<ExchangeHistoryEntry>(), new ExchangeHistoryEntry(
            now, 10, "Spend 10 → get 100", ExchangeFillStatus.Filled, 10, 100, 100, 12, 20));
        Check(history.Count == 1 && history[0].BestRateText == "10:1" && history[0].WantedBestRateText == "12:1",
            "History records first neutral observation");
        history = ExchangeGuide.Remember(history, new ExchangeHistoryEntry(
            now.AddSeconds(1), 10, "Spend 10 → get 100", ExchangeFillStatus.Filled, 10, 90, 95, 12, 18));
        Check(history.Count == 1 && history[0].OfferedDepth == 95 && history[0].WantedDepth == 18,
            "Consecutive duplicate fill updates latest depth instead of spamming history");
        for (var i = 0; i < 12; i++)
            history = ExchangeGuide.Remember(history, new ExchangeHistoryEntry(
                now.AddSeconds(2 + i), 100 + i, $"Spend {100 + i} → get {1000 + i * 10}", ExchangeFillStatus.Filled,
                100 + i, 100, 100 + i, 12, 20));
        Check(history.Count == ExchangeGuide.HistoryLimit && history[0].HaveQty == 104 && history[^1].HaveQty == 111,
            "History remains bounded to the newest eight observations");

        // Settings defaults: existing/legacy fields remain loadable and unchanged.
        var cfg = new CurrencyExchangeSettings();
        Check(cfg.Enabled && cfg.MaxRows == 8 && !cfg.Collapsed && !cfg.ArbitrageEnabled && cfg.MinSpreadPct is >= 3 and <= 5,
            "Exchange settings retain existing defaults and legacy compatibility fields");
        Check(ExchangeArbitrage.FormatPct(null) == "—" && ExchangeArbitrage.FormatPct(double.NaN) == "—" &&
              ExchangeArbitrage.FormatPct(4.04) == "+4.0%" && ExchangeArbitrage.FormatPct(-4.06) == "-4.1%" &&
              ExchangeArbitrage.FormatPct(0.04) == "0%",
            "Gross spread percentage formatting and rounding");
        Check(ExchangeArbitrage.FormatRate(0) == "—" && ExchangeArbitrage.FormatRate(double.NaN) == "—" &&
              ExchangeArbitrage.FormatRate(double.PositiveInfinity) == "—" &&
              ExchangeArbitrage.FormatRate(324) == "324:1" && ExchangeArbitrage.FormatRate(0.01) == "1:100",
            "Rate formatting handles zero/non-finite and inverted quotes");
        Check(ExchangeAnalysis.CaveatText.Contains("fees", StringComparison.OrdinalIgnoreCase) &&
              ExchangeAnalysis.CaveatText.Contains("gold", StringComparison.OrdinalIgnoreCase) &&
              ExchangeAnalysis.CaveatText.Contains("not net profit", StringComparison.OrdinalIgnoreCase) &&
              ExchangeAnalysis.CaveatText.Contains("reference only", StringComparison.OrdinalIgnoreCase) &&
              !ExchangeAnalysis.CaveatText.Contains("gain", StringComparison.OrdinalIgnoreCase),
            "Analysis caveat labels reverse reference-only and gross spread as not net profit");
    }
}
