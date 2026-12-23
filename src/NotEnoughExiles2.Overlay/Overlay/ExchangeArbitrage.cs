using System.Globalization;
using NotEnoughExiles2.Core.Game;

namespace NotEnoughExiles2.Overlay;

public enum ExchangeFillStatus { Empty, NoWholeLot, Partial, InsufficientStock, Filled }

public enum ExchangeReferenceStatus { Disabled, Missing, Stale, LowConfidence, Ok }

/// <summary>Whole-lot simulation of spending the panel's actual "I Have" quantity down the offered ladder.
/// Stock is in WANT units (same convention as Poe2CurrencyExchange / ExchangeGuide.Fill).</summary>
public readonly record struct ExchangeFill(
    int HaveQty, long SpentHave, long LeftHave, long ReceivedWant,
    ExchangeFillStatus Status, double EffectiveRate)
{
    public bool HasFill => SpentHave > 0 && ReceivedWant > 0;
}

public readonly record struct ExchangeMarketQuote(string Name, double Exalted, string Category, bool LowConfidence = false);

/// <summary>Explicitly ordered reference rate from the shared PriceBook: WANT units per 1 HAVE unit.
/// Only call with a structurally confirmed Have→Want order; no name/rate-proximity guessing exists.
/// Stale/Missing/Disabled/LowConfidence are never valid and produce no spreads or favorable signals.</summary>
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

/// <summary>Gross percentage spread vs an explicit reference (not net profit; fees/gold are not modeled).</summary>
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
    bool BestRowGood,
    bool Good,
    string Flags)
{
    public const string CaveatText = "Neutral live ladder and whole-lot fill — reverse side is reference only. Gross spread (if any) excludes market fees and gold costs and is not net profit.";
    public IReadOnlyList<ExchangeHistoryEntry> History { get; init; } = Array.Empty<ExchangeHistoryEntry>();
    public string Caveat => CaveatText;
    public string BestRateText => ExchangeArbitrage.FormatRate(BestRate);
    public string ReferenceRateText => Reference.Valid ? ExchangeArbitrage.FormatRate(Reference.Rate) : "—";
    public string FillAvgRateText => ExchangeArbitrage.FormatRate(Fill.HasFill ? Fill.EffectiveRate : 0);
    public string BestSpreadText => ExchangeArbitrage.FormatPct(BestSpreadPct);
    public string FillSpreadText => ExchangeArbitrage.FormatPct(FillSpreadPct);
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

    private static bool QuoteMatchesRequest(ExchangeMarketQuote quote, string requestedName) =>
        !string.IsNullOrWhiteSpace(quote.Name) &&
        string.Equals(quote.Name.Trim(), requestedName, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(quote.Category, "Currency", StringComparison.OrdinalIgnoreCase) &&
        double.IsFinite(quote.Exalted) && quote.Exalted > 0;

    /// <summary>Resolve an explicit Have→Want cross-rate from a confirmed ordered pair. There is no fallback
    /// orientation guessing: swapped pairs invert only when the caller supplies the swapped order.</summary>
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
            !QuoteMatchesRequest(h, have) || !QuoteMatchesRequest(w, want))
            return new ExchangeReference(have, want, 0, 0, 0, ExchangeReferenceStatus.Missing, fetchedUtc);
        var hName = h.Name.Trim();
        var wName = w.Name.Trim();
        var rate = h.Exalted / w.Exalted;
        if (!double.IsFinite(rate) || rate <= 0)
            return new ExchangeReference(hName, wName, h.Exalted, w.Exalted, 0, ExchangeReferenceStatus.Missing, fetchedUtc);
        var status = IsStale(fetchedUtc, nowUtc, maxAge)
            ? ExchangeReferenceStatus.Stale
            : h.LowConfidence || w.LowConfidence
                ? ExchangeReferenceStatus.LowConfidence
                : ExchangeReferenceStatus.Ok;
        return new ExchangeReference(hName, wName, h.Exalted, w.Exalted, rate, status, fetchedUtc);
    }

    /// <summary>Legacy signature kept fail-closed: unordered panel text names and the observed best rate are
    /// not structural direction evidence, so no reference is inferred from rate proximity.</summary>
    public static ExchangeReference ResolvePair(
        IReadOnlyList<string>? names,
        Func<string, ExchangeMarketQuote?> lookup,
        DateTime fetchedUtc, DateTime nowUtc, TimeSpan maxAge,
        double observedBestRate)
        => ExchangeReference.Missing;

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

        double? bestSpread = null, fillSpread = null;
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
            }
        }

        var pair = !string.IsNullOrWhiteSpace(pairText)
            ? pairText!
            : !string.IsNullOrWhiteSpace(haveName) && !string.IsNullOrWhiteSpace(wantName)
                ? $"{haveName} → {wantName}"
                : "I Have → I Want";
        var flags = BuildFlags(arbitrageEnabled, reference, fill, bestSpread, fillSpread);
        return new ExchangeAnalysis(arbitrageEnabled, haveName ?? "", wantName ?? "", pair,
            bestRate, bestStock, offeredDepth, wantedBest, wantedDepth, reference, fill,
            bestSpread, fillSpread, bestGood, good, flags);
    }

    private static string BuildFlags(bool enabled, ExchangeReference reference, ExchangeFill fill,
        double? bestSpread, double? fillSpread)
    {
        var parts = new List<string>();
        if (enabled)
        {
            if (reference.Status == ExchangeReferenceStatus.Stale) parts.Add("stale pricing");
            else if (reference.Status == ExchangeReferenceStatus.LowConfidence) parts.Add("low-confidence pricing");
            else if (reference.Status == ExchangeReferenceStatus.Missing) parts.Add("no reference");
            if (reference.Valid)
            {
                if (fill.HasFill && fillSpread is { } fs) parts.Add($"gross spread {FormatPct(fs)}");
                else if (bestSpread is { } bs) parts.Add($"gross best row {FormatPct(bs)}");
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
}
