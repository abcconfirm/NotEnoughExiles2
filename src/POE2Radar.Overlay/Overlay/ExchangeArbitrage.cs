using System.Globalization;
using POE2Radar.Core.Game;

namespace POE2Radar.Overlay;

public enum ExchangeFillStatus { Empty, NoWholeLot, Partial, InsufficientStock, Filled }

public enum ExchangeReferenceStatus { Disabled, Missing, Stale, Ok }

/// <summary>Whole-lot simulation of spending the panel's "I Have" quantity down the offered ladder.
/// Stock is in WANT units (same convention as Poe2CurrencyExchange / ExchangeGuide.Fill).</summary>
public readonly record struct ExchangeFill(
    int HaveQty, long SpentHave, long LeftHave, long ReceivedWant,
    ExchangeFillStatus Status, double EffectiveRate)
{
    public bool HasFill => SpentHave > 0 && ReceivedWant > 0;
}

public readonly record struct ExchangeMarketQuote(string Name, double Exalted, string Category);

/// <summary>Reference rate from the shared PriceBook: WANT units per 1 HAVE unit. Ok is fresh and usable;
/// Missing/Stale/Disabled are never valid and must not produce gains or favorable markers.</summary>
public sealed record ExchangeReference(
    string HaveName, string WantName, double HaveEx, double WantEx,
    double Rate, ExchangeReferenceStatus Status, DateTime FetchedUtc)
{
    public bool Valid => Status == ExchangeReferenceStatus.Ok &&
        double.IsFinite(Rate) && Rate > 0 &&
        double.IsFinite(HaveEx) && HaveEx > 0 &&
        double.IsFinite(WantEx) && WantEx > 0;

    public static readonly ExchangeReference Disabled = new("", "", 0, 0, 0, ExchangeReferenceStatus.Disabled, DateTime.MinValue);
    public static readonly ExchangeReference Missing = new("", "", 0, 0, 0, ExchangeReferenceStatus.Missing, DateTime.MinValue);
}

public readonly record struct ExchangeRowVerdict(double? SpreadPct, bool Favorable);

public sealed record ExchangeAnalysis(
    bool ArbitrageEnabled,
    string HaveName,
    string WantName,
    string PairText,
    double BestRate,
    long BestStock,
    long OfferedDepth,
    double WantedBestRate,
    long WantedDepth,
    ExchangeReference Reference,
    ExchangeFill Fill,
    double? BestSpreadPct,
    double? FillSpreadPct,
    double? GainEx,
    bool BestRowGood,
    bool Good,
    string Flags)
{
    public const string CaveatText = "Indicative only — excludes market fees and gold costs; stale pricing may be wrong.";
    public string Caveat => CaveatText;
    public string BestRateText => ExchangeArbitrage.FormatRate(BestRate);
    public string ReferenceRateText => Reference.Valid ? ExchangeArbitrage.FormatRate(Reference.Rate) : "—";
    public string FillAvgRateText => ExchangeArbitrage.FormatRate(Fill.HasFill ? Fill.EffectiveRate : 0);
    public string BestSpreadText => ExchangeArbitrage.FormatPct(BestSpreadPct);
    public string FillSpreadText => ExchangeArbitrage.FormatPct(FillSpreadPct);
    public string GainText => ExchangeArbitrage.FormatEx(GainEx);
    public string FillText => ExchangeArbitrage.FormatFill(Fill);
}

public static class ExchangeArbitrage
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static ExchangeFill ComputeFill(IReadOnlyList<ExchangeRow> rows, int haveQty)
    {
        if (haveQty <= 0 || rows is null || rows.Count == 0)
            return new ExchangeFill(haveQty, 0, Math.Max(0, haveQty), 0, ExchangeFillStatus.Empty, 0);
        long left = haveQty, spent = 0, received = 0;
        var capacityLeft = false;
        foreach (var row in rows)
        {
            if (row.Give <= 0 || row.Get <= 0 || row.Stock <= 0) continue;
            var availableLots = row.Stock / row.Get;
            if (availableLots <= 0) continue;
            var lots = Math.Min(left / row.Give, availableLots);
            if (lots > 0)
            {
                var pay = lots * row.Give;
                var get = lots * row.Get;
                left -= pay; spent += pay; received += get;
                availableLots -= lots;
            }
            if (availableLots > 0) capacityLeft = true;
            if (left == 0) break;
        }
        var status = received == 0
            ? ExchangeFillStatus.NoWholeLot
            : left == 0
                ? ExchangeFillStatus.Filled
                : capacityLeft ? ExchangeFillStatus.Partial : ExchangeFillStatus.InsufficientStock;
        var eff = spent > 0 ? received / (double)spent : 0;
        if (!double.IsFinite(eff)) eff = 0;
        return new ExchangeFill(haveQty, spent, left, received, status, eff);
    }

    public static string FormatFill(ExchangeFill fill)
    {
        if (fill.Status == ExchangeFillStatus.Empty) return "";
        if (fill.Status == ExchangeFillStatus.NoWholeLot || fill.ReceivedWant <= 0)
            return "No whole lot at the listed rates";
        var text = $"Spend {fill.SpentHave.ToString("N0", Inv)} → get {fill.ReceivedWant.ToString("N0", Inv)}";
        return fill.LeftHave > 0
            ? $"{text}  ·  {fill.LeftHave.ToString("N0", Inv)} left"
            : text;
    }

    public static bool IsStale(DateTime fetchedUtc, DateTime nowUtc, TimeSpan maxAge)
    {
        if (fetchedUtc == DateTime.MinValue || fetchedUtc > nowUtc) return true;
        if (maxAge <= TimeSpan.Zero) maxAge = TimeSpan.FromMinutes(120);
        return nowUtc - fetchedUtc >= maxAge;
    }

    private static bool UsableQuote(ExchangeMarketQuote quote, string requestedName) =>
        !string.IsNullOrWhiteSpace(quote.Name) &&
        string.Equals(quote.Name.Trim(), requestedName, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(quote.Category, "Currency", StringComparison.OrdinalIgnoreCase) &&
        double.IsFinite(quote.Exalted) && quote.Exalted > 0;

    public static ExchangeReference ResolveReference(
        string? haveName, string? wantName,
        Func<string, ExchangeMarketQuote?> lookup,
        DateTime fetchedUtc, DateTime nowUtc, TimeSpan maxAge)
    {
        var have = haveName?.Trim() ?? "";
        var want = wantName?.Trim() ?? "";
        if (have.Length == 0 || want.Length == 0 || lookup is null ||
            string.Equals(have, want, StringComparison.OrdinalIgnoreCase))
            return new ExchangeReference(have, want, 0, 0, 0, ExchangeReferenceStatus.Missing, fetchedUtc);
        var hq = lookup(have); var wq = lookup(want);
        if (hq is not { } h || wq is not { } w ||
            !UsableQuote(h, have) || !UsableQuote(w, want))
            return new ExchangeReference(have, want, 0, 0, 0, ExchangeReferenceStatus.Missing, fetchedUtc);
        var hName = h.Name.Trim();
        var wName = w.Name.Trim();
        var rate = h.Exalted / w.Exalted;
        if (!double.IsFinite(rate) || rate <= 0)
            return new ExchangeReference(hName, wName, h.Exalted, w.Exalted, 0, ExchangeReferenceStatus.Missing, fetchedUtc);
        var stale = IsStale(fetchedUtc, nowUtc, maxAge);
        return new ExchangeReference(hName, wName, h.Exalted, w.Exalted, rate,
            stale ? ExchangeReferenceStatus.Stale : ExchangeReferenceStatus.Ok, fetchedUtc);
    }

    /// <summary>Experimental pair-direction inference: try both Have→Want orders for the two Currency
    /// names found in the panel text, and keep one only when the displayed best offered rate clearly
    /// singles out that direction (not near 1:1) and its cross-rate is plausibly close (within 2x).
    /// Stale/missing/mismatched quotes or an ambiguous/unavailable observed rate produce no valid
    /// reference, so no gain or favorable marker is emitted.</summary>
    public static ExchangeReference ResolvePair(
        IReadOnlyList<string>? names,
        Func<string, ExchangeMarketQuote?> lookup,
        DateTime fetchedUtc, DateTime nowUtc, TimeSpan maxAge,
        double observedBestRate)
    {
        if (names is not { Count: 2 }) return ExchangeReference.Missing;
        var a = names[0]?.Trim() ?? "";
        var b = names[1]?.Trim() ?? "";
        var ab = ResolveReference(a, b, lookup, fetchedUtc, nowUtc, maxAge);
        var ba = ResolveReference(b, a, lookup, fetchedUtc, nowUtc, maxAge);
        if (!ab.Valid && !ba.Valid)
            return ab.Status == ExchangeReferenceStatus.Stale ? ab :
                ba.Status == ExchangeReferenceStatus.Stale ? ba : ExchangeReference.Missing;
        if (!ab.Valid) return ba;
        if (!ba.Valid) return ab;
        if (!double.IsFinite(observedBestRate) || observedBestRate <= 0)
            return ExchangeReference.Missing;

        var logObserved = Math.Log(observedBestRate);
        var forwardDistance = Math.Abs(Math.Log(ab.Rate) - logObserved);
        var reverseDistance = Math.Abs(Math.Log(ba.Rate) - logObserved);
        if (!double.IsFinite(forwardDistance) || !double.IsFinite(reverseDistance))
            return ExchangeReference.Missing;
        // Reciprocal cross-rates are equally near a 1:1 displayed rate; require a clear factor-of-two
        // preference before choosing a direction so ambiguous inference cannot invent a favorable spread.
        if (Math.Abs(forwardDistance - reverseDistance) < DirectionGap)
            return ExchangeReference.Missing;
        var chosen = forwardDistance < reverseDistance ? ab : ba;
        // Reject a near match picked from unrelated panel text or mismatched quotes.
        if (Math.Min(forwardDistance, reverseDistance) > MaxDirectionMismatch)
            return ExchangeReference.Missing;
        return chosen;
    }

    private static readonly double DirectionGap = Math.Log(2.0);
    private static readonly double MaxDirectionMismatch = Math.Log(2.0);

    /// <summary>Find a PriceBook currency name inside a panel text line (exact, after/before a colon,
    /// or a whitespace-token suffix such as "Divine Orb" inside "I Want: Divine Orb").</summary>
    public static string? MatchCurrencyName(string? text, Func<string, ExchangeMarketQuote?> lookup)
    {
        if (string.IsNullOrWhiteSpace(text) || lookup is null) return null;
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var q = TryQuote(line, lookup);
            if (q is { } exact) return exact.Name;
            var sep = line.LastIndexOfAny([':', '：']);
            if (sep >= 0)
            {
                q = TryQuote(line[(sep + 1)..].Trim(), lookup);
                if (q is { } after) return after.Name;
                q = TryQuote(line[..sep].Trim(), lookup);
                if (q is { } before) return before.Name;
            }
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 1; i < parts.Length; i++)
            {
                var suffix = string.Join(" ", parts, i, parts.Length - i);
                if (suffix.Length > 80) continue;
                q = TryQuote(suffix, lookup);
                if (q is { } suffixHit) return suffixHit.Name;
            }
        }
        return null;
    }

    public static List<string> FindCurrencyNames(IEnumerable<string>? texts, Func<string, ExchangeMarketQuote?> lookup)
    {
        var found = new List<string>();
        if (texts is null || lookup is null) return found;
        foreach (var text in texts)
        {
            var name = MatchCurrencyName(text, lookup);
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (!found.Exists(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)))
            {
                found.Add(name);
                if (found.Count >= 8) break;
            }
        }
        return found;
    }

    private static ExchangeMarketQuote? TryQuote(string candidate, Func<string, ExchangeMarketQuote?> lookup)
    {
        if (string.IsNullOrWhiteSpace(candidate) || candidate.Length > 80) return null;
        var q = lookup(candidate);
        if (q is { } v && !string.IsNullOrWhiteSpace(v.Name) &&
            double.IsFinite(v.Exalted) && v.Exalted > 0)
            return v;
        return null;
    }

    public static ExchangeRowVerdict EvaluateRow(ExchangeRow row, ExchangeReference? reference, double minSpreadPct)
    {
        if (reference is not { Valid: true } ||
            row.Give <= 0 || row.Get <= 0 || row.Stock <= 0 ||
            !double.IsFinite(row.Ratio) || row.Ratio <= 0)
            return new ExchangeRowVerdict(null, false);
        var spread = (row.Ratio / reference.Rate - 1) * 100.0;
        if (!double.IsFinite(spread)) return new ExchangeRowVerdict(null, false);
        var min = double.IsFinite(minSpreadPct) ? Math.Max(0, minSpreadPct) : 0;
        return new ExchangeRowVerdict(spread, spread >= min);
    }

    public static ExchangeAnalysis Analyze(
        IReadOnlyList<ExchangeRow> offered,
        IReadOnlyList<ExchangeRow> wanted,
        int haveQty,
        bool arbitrageEnabled,
        double minSpreadPct,
        ExchangeReference? reference = null,
        string haveName = "",
        string wantName = "",
        string? pairText = null)
    {
        offered ??= Array.Empty<ExchangeRow>();
        wanted ??= Array.Empty<ExchangeRow>();
        reference ??= ExchangeReference.Disabled;
        var min = double.IsFinite(minSpreadPct) ? Math.Clamp(minSpreadPct, 0, 100) : 4.0;
        var fill = ComputeFill(offered, haveQty);
        var bestRow = offered.Count > 0 ? offered[0] : default;
        var bestRate = double.IsFinite(bestRow.Ratio) && bestRow.Ratio > 0 ? bestRow.Ratio : 0;
        var bestStock = bestRow.Stock > 0 ? bestRow.Stock : 0;
        long offeredDepth = 0, wantedDepth = 0;
        foreach (var r in offered) if (r.Stock > 0) offeredDepth += r.Stock;
        foreach (var r in wanted) if (r.Stock > 0) wantedDepth += r.Stock;
        var wantedBest = wanted.Count > 0 && double.IsFinite(wanted[0].Ratio) && wanted[0].Ratio > 0
            ? wanted[0].Ratio : 0;

        double? bestSpread = null, fillSpread = null, gain = null;
        bool bestGood = false, good = false;
        if (arbitrageEnabled && reference.Valid)
        {
            if (bestRate > 0)
            {
                var verdict = EvaluateRow(bestRow, reference, min);
                bestSpread = verdict.SpreadPct;
                bestGood = verdict.Favorable;
            }
            if (fill.HasFill)
            {
                var spread = (fill.EffectiveRate / reference.Rate - 1) * 100.0;
                if (double.IsFinite(spread))
                {
                    fillSpread = spread;
                    good = spread >= min;
                }
                var g = fill.ReceivedWant * reference.WantEx - fill.SpentHave * reference.HaveEx;
                if (double.IsFinite(g)) gain = g;
            }
            else gain = 0;
        }

        var pair = !string.IsNullOrWhiteSpace(pairText)
            ? pairText!
            : !string.IsNullOrWhiteSpace(haveName) && !string.IsNullOrWhiteSpace(wantName)
                ? $"{haveName} → {wantName}"
                : "I Have → I Want";
        var flags = BuildFlags(arbitrageEnabled, reference, fill, bestSpread, fillSpread, bestGood, good, min);
        return new ExchangeAnalysis(arbitrageEnabled, haveName ?? "", wantName ?? "", pair,
            bestRate, bestStock, offeredDepth, wantedBest, wantedDepth, reference, fill,
            bestSpread, fillSpread, gain, bestGood, good, flags);
    }

    private static string BuildFlags(bool enabled, ExchangeReference reference, ExchangeFill fill,
        double? bestSpread, double? fillSpread, bool bestGood, bool good, double min)
    {
        if (!enabled) return "helper off";
        var parts = new List<string>();
        if (reference.Status is ExchangeReferenceStatus.Missing or ExchangeReferenceStatus.Disabled or ExchangeReferenceStatus.Stale)
            parts.Add(reference.Status == ExchangeReferenceStatus.Stale ? "stale pricing" : "no reference");
        if (reference.Valid)
        {
            if (good) parts.Add("GOOD");
            else if (bestGood) parts.Add("best row favorable");
            if (!good && fill.HasFill && fillSpread is { } fs)
            {
                if (!bestGood) parts.Add(fs < 0 ? "below market" : $"below {min.ToString("0.#", Inv)}% spread");
            }
            else if (!fill.HasFill && bestSpread is { } bs && !bestGood)
            {
                parts.Add(bs < 0 ? "below market" : $"below {min.ToString("0.#", Inv)}% spread");
            }
        }
        switch (fill.Status)
        {
            case ExchangeFillStatus.Empty: parts.Add("no quantity"); break;
            case ExchangeFillStatus.NoWholeLot: parts.Add("no whole lot"); break;
            case ExchangeFillStatus.Partial:
                parts.Add($"partial fill · {fill.LeftHave.ToString("N0", Inv)} left"); break;
            case ExchangeFillStatus.InsufficientStock:
                parts.Add($"insufficient stock · {fill.LeftHave.ToString("N0", Inv)} left"); break;
            case ExchangeFillStatus.Filled: parts.Add("whole fill"); break;
        }
        return parts.Count > 0 ? string.Join(" · ", parts) : "";
    }

    public static string FormatRate(double rate)
    {
        if (!double.IsFinite(rate) || rate <= 0) return "—";
        if (rate >= 1) return rate.ToString("0.##", Inv) + ":1";
        var inv = 1.0 / rate;
        if (!double.IsFinite(inv) || inv <= 0) return "—";
        return "1:" + inv.ToString("0.##", Inv);
    }

    public static string FormatPct(double? pct)
    {
        if (pct is not { } v || !double.IsFinite(v)) return "—";
        var r = Math.Round(v, 1, MidpointRounding.AwayFromZero);
        if (r == 0) return "0%";
        return r.ToString("+0.0;-0.0", Inv) + "%";
    }

    public static string FormatEx(double? ex)
    {
        if (ex is not { } v || !double.IsFinite(v)) return "—";
        var r = Math.Round(v, 2, MidpointRounding.AwayFromZero);
        if (r == 0) return "0 ex";
        return r.ToString("+0.##;-0.##", Inv) + " ex";
    }
}
