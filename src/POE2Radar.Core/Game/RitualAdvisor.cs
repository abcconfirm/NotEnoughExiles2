using System.Globalization;

namespace POE2Radar.Core.Game;

/// <summary>
/// Configurable thresholds for <see cref="RitualAdvisor"/>. The advisor itself is pure: it never reads
/// memory, prices or game state and never sends input.
/// <list type="bullet">
/// <item><b>ReserveTribute</b> (default 1200): tribute held back for future deferrals unless the page is
/// marked final page / no defer risk.</item>
/// <item><b>MinValuePerTributeEx</b> (default 0.005 Ex/tribute): minimum market value per tribute for a
/// reward to be considered a good Take, and the benchmark used to judge whether a page's taken value is
/// low relative to the reroll cost.</item>
/// <item><b>ValuableMinEx</b> (default 5 Ex): minimum absolute market value for an unaffordable or
/// reserve-breaking reward to be worth deferring.</item>
/// </list>
/// </summary>
public sealed record RitualAdvisorConfig(
    double ReserveTribute = 1200,
    double MinValuePerTributeEx = 0.005,
    double ValuableMinEx = 5);

public enum RitualRewardAction
{
    Take = 0,
    Defer = 1,
    Pass = 2,
}

/// <summary>One reward on the current Ritual tribute-shop page. Values/costs are nullable so unknown data
/// is never guessed. <see cref="ValueEx"/> is the stack total in Exalted; <see cref="TributeCost"/> and
/// <see cref="DeferCost"/> are the total tribute amounts for the reward stack.</summary>
public readonly record struct RitualRewardOffer(
    int Slot,
    string Name,
    double? ValueEx,
    double? TributeCost,
    double? DeferCost = null,
    int Stack = 1);

public sealed record RitualRewardDecision(
    int Slot,
    string Name,
    int Stack,
    RitualRewardAction Action,
    string Reason,
    double? ValueEx,
    double? TributeCost,
    double? DeferCost,
    double? ValuePerTribute,
    bool Affordable,
    bool FitsReserve,
    bool Valuable,
    bool DeferAvailable);

public sealed record RitualPagePlan(
    bool FinalPage,
    double TributeBefore,
    double ReserveTribute,
    double TributeAfterActions,
    double TotalTakenValueEx,
    double? RerollCost,
    int? RerollsRemaining,
    bool RerollAffordable,
    bool LowValueForReroll,
    bool RecommendReroll,
    string Banner,
    string Reason,
    double? TributeAfterReroll,
    bool OfferLeftoverToKing,
    double LeftoverForKing,
    string? Warning,
    IReadOnlyList<RitualRewardDecision> Rewards);

/// <summary>One live reward read from the open Ritual tribute shop, priced by stack total for the dashboard.</summary>
public sealed record RitualShopReward(
    int Slot,
    string Name,
    string Rarity,
    bool Identified,
    int Stack,
    double? UnitValueEx,
    double? TotalValueEx,
    bool LowConfidence,
    int? TributeCost = null,
    int? DeferCost = null);

/// <summary>Live shop snapshot published in <c>RadarState</c>. <see cref="PageKey"/> changes when the
/// reward grid changes, so manual browser inputs for an old page can be rejected.</summary>
public sealed record RitualShopSnapshot(string PageKey, IReadOnlyList<RitualShopReward> Rewards,
    int? Balance, int? RerollCost, int? RerollsRemaining);

/// <summary>
/// Pure Ritual Reward Advisor. Plans against ONE tribute budget: Take good value-per-tribute rewards that
/// are affordable while keeping the configured reserve, Defer valuable rewards that are unaffordable or
/// reserve-breaking (paying the defer cost from the same balance), otherwise Pass. Unknown costs
/// are never assumed. On the final page (no defer risk) the reserve is ignored and deferral is unavailable.
/// The page banner keeps or recommends a reroll when the taken value is below the reroll benchmark
/// (<c>RerollCost × MinValuePerTributeEx</c>) and the reroll still fits after actions and reserve; it warns
/// when tribute after actions falls below the reserve and suggests offering leftover tribute over the
/// reserve to the King for an Audience when no reroll is recommended.
/// </summary>
public static class RitualAdvisor
{
    private const double Epsilon = 1e-9;

    /// <summary>Stack-aware total value: unit Exalted × stack count (at least 1).</summary>
    public static double StackTotal(double unitValueEx, int stack) =>
        (double.IsFinite(unitValueEx) && unitValueEx > 0 ? unitValueEx : 0) * Math.Max(1, stack);

    public static RitualPagePlan Plan(
        IReadOnlyList<RitualRewardOffer> offers,
        double tribute,
        double? rerollCost,
        int? rerollsRemaining,
        bool finalPage,
        RitualAdvisorConfig? config = null)
    {
        config ??= new RitualAdvisorConfig();
        var reserveCfg = FiniteNonNegative(config.ReserveTribute, 1200);
        var minDensity = FiniteNonNegative(config.MinValuePerTributeEx, 0.005);
        var valuableMin = FiniteNonNegative(config.ValuableMinEx, 5);
        var startTribute = FiniteNonNegative(tribute, 0);
        var reserve = finalPage ? 0 : reserveCfg;
        var reroll = rerollCost is { } rc && double.IsFinite(rc) && rc >= 0 ? rc : (double?)null;
        int? rerolls = rerollsRemaining is { } rr ? Math.Max(0, rr) : null;
        var inputs = offers ?? Array.Empty<RitualRewardOffer>();

        var states = new List<OfferState>(inputs.Count);
        for (var i = 0; i < inputs.Count; i++)
        {
            var o = inputs[i];
            var name = string.IsNullOrWhiteSpace(o.Name) ? $"Reward {o.Slot + 1}" : o.Name.Trim();
            var stack = o.Stack > 0 ? o.Stack : 1;
            var value = o.ValueEx is { } v && double.IsFinite(v) && v >= 0 ? v : (double?)null;
            var cost = o.TributeCost is { } c && double.IsFinite(c) && c >= 0 ? c : (double?)null;
            var defer = o.DeferCost is { } d && double.IsFinite(d) && d >= 0 ? d : (double?)null;
            states.Add(new OfferState(i, o.Slot, name, stack, value, cost, defer));
        }

        foreach (var s in states)
        {
            if (!s.CostKnown && !s.ValueKnown)
            {
                s.Action = RitualRewardAction.Pass;
                s.Reason = "Tribute cost and market value not provided";
                continue;
            }
            if (!s.CostKnown)
            {
                s.Action = RitualRewardAction.Pass;
                s.Reason = "Tribute cost not provided";
                continue;
            }
            if (!s.ValueKnown)
            {
                s.Action = RitualRewardAction.Pass;
                s.Reason = "Market value unknown";
                continue;
            }
            if (s.Value!.Value <= 0)
            {
                s.Action = RitualRewardAction.Pass;
                s.Reason = "No market value";
                continue;
            }
            s.Density = s.Cost!.Value <= 0 ? double.PositiveInfinity : s.Value.Value / s.Cost.Value;
            s.Good = s.Density >= minDensity - Epsilon;
            s.Valuable = s.Value.Value >= valuableMin - Epsilon;
        }

        var balance = startTribute;
        bool Le(double a, double b) => a <= b + Epsilon;
        bool Affordable(double cost) => cost <= 0 || Le(cost, balance);
        bool FitsReserve(double cost) => cost <= 0 || Le(cost, balance - reserve);

        // Phase 1: good-ratio rewards that fit the reserve, best value per tribute first.
        var takeOrder = states
            .Where(s => s.Action is null && s.Good)
            .OrderByDescending(s => s.Density)
            .ThenBy(s => s.Slot)
            .ThenBy(s => s.Index)
            .ToList();
        foreach (var s in takeOrder)
        {
            var cost = s.Cost!.Value;
            if (!Affordable(cost) || !FitsReserve(cost)) continue;
            s.Action = RitualRewardAction.Take;
            s.Reason = cost <= 0
                ? "Free reward"
                : $"Good value per tribute ({FormatNumber(s.Value!.Value / cost)} ex/tribute) and affordable while keeping the {FormatNumber(reserve)} reserve";
            balance -= cost;
        }

        // Phase 2: defer valuable blocked rewards (paying the defer cost from the same balance),
        // otherwise explain the pass. Processed in slot order for a deterministic single-budget plan.
        foreach (var s in states.Where(s => s.Action is null).OrderBy(s => s.Slot).ThenBy(s => s.Index))
        {
            var cost = s.Cost!.Value;
            var value = s.Value!.Value;
            var affordableNow = Affordable(cost);
            var fitsReserveNow = FitsReserve(cost);

            if (s.Good)
            {
                if (s.Valuable && !finalPage && s.Defer is { } deferCost && Le(deferCost, balance))
                {
                    s.Action = RitualRewardAction.Defer;
                    s.Reason = affordableNow
                        ? $"Valuable ({FormatNumber(value)} ex) but would break the {FormatNumber(reserve)} reserve; defer for {FormatNumber(deferCost)} tribute"
                        : $"Valuable ({FormatNumber(value)} ex) but unaffordable ({FormatNumber(cost)} > {FormatNumber(balance)} tribute); defer for {FormatNumber(deferCost)} tribute";
                    balance -= deferCost;
                    continue;
                }
                s.Action = RitualRewardAction.Pass;
                if (!affordableNow)
                    s.Reason = $"Unaffordable ({FormatNumber(cost)} > {FormatNumber(balance)} tribute){DeferFailure(s, finalPage)}";
                else if (!fitsReserveNow)
                    s.Reason = $"Would break the {FormatNumber(reserve)} reserve{DeferFailure(s, finalPage)}";
                else
                    s.Reason = "Not selected within the single tribute budget";
                continue;
            }

            var densityText = s.Cost!.Value <= 0 ? "free" : FormatNumber(s.Density);
            var lowReason = $"Below minimum value per tribute ({densityText} < {FormatNumber(minDensity)} ex/tribute)";
            if (affordableNow && fitsReserveNow)
            {
                s.Action = RitualRewardAction.Pass;
                s.Reason = lowReason;
                continue;
            }
            if (s.Valuable && !finalPage && s.Defer is { } deferCost2 && Le(deferCost2, balance))
            {
                s.Action = RitualRewardAction.Defer;
                s.Reason = affordableNow
                    ? $"Valuable ({FormatNumber(value)} ex) but below minimum ratio and would break the {FormatNumber(reserve)} reserve; defer for {FormatNumber(deferCost2)} tribute"
                    : $"Valuable ({FormatNumber(value)} ex) but unaffordable ({FormatNumber(cost)} tribute) and below minimum ratio; defer for {FormatNumber(deferCost2)} tribute";
                balance -= deferCost2;
                continue;
            }
            s.Action = RitualRewardAction.Pass;
            s.Reason = affordableNow
                ? $"{lowReason} and would break the {FormatNumber(reserve)} reserve{DeferFailure(s, finalPage)}"
                : $"{lowReason} and unaffordable{DeferFailure(s, finalPage)}";
        }

        var tributeAfter = Math.Max(0, balance);
        if (tributeAfter < Epsilon) tributeAfter = 0;
        var totalTaken = 0.0;
        foreach (var s in states)
        {
            if (s.Action == RitualRewardAction.Take && s.Value is { } v) totalTaken += v;
        }

        string? warning = null;
        if (!finalPage && tributeAfter < reserve - Epsilon)
            warning = $"Future defer shortfall: {FormatNumber(tributeAfter)} tribute left, below the {FormatNumber(reserve)} reserve.";

        var lowValue = reroll is > 0 && totalTaken < reroll.Value * minDensity - Epsilon;
        var availableAfterReserve = Math.Max(0, tributeAfter - reserve);
        var rerollAffordable = reroll is { } rcheck && Le(rcheck, availableAfterReserve) && Le(rcheck, tributeAfter);
        var hasRerolls = rerolls is null || rerolls.Value > 0;
        var needsPrice = states.Any(s => !s.CostKnown || !s.ValueKnown);
        var needsFee = !finalPage && states.Any(s => s.Valuable && s.Action == RitualRewardAction.Pass &&
            s.Defer is null && (!Affordable(s.Cost ?? 0) || !FitsReserve(s.Cost ?? 0)));
        var pending = needsPrice || needsFee;
        var recommendReroll = !pending && !finalPage && lowValue && rerollAffordable && hasRerolls;
        double? tributeAfterReroll = recommendReroll ? Math.Max(0, tributeAfter - reroll!.Value) : null;

        string banner;
        string reason;
        if (pending)
        {
            banner = "Keep";
            reason = needsFee ? "Open Defer in game to check fees before rerolling."
                : "Check rewards with missing prices before rerolling.";
        }
        else if (recommendReroll)
        {
            banner = "Reroll";
            reason = $"Low page value ({FormatNumber(totalTaken)} ex) vs reroll cost {FormatNumber(reroll!.Value)} tribute; {FormatNumber(tributeAfterReroll!.Value)} tribute remains after reroll (reserve {FormatNumber(reserve)})."
                + (rerolls is null ? " Rerolls remaining not provided." : "");
        }
        else
        {
            banner = "Keep";
            if (lowValue && !hasRerolls)
                reason = "Low page value, but no rerolls remaining.";
            else if (lowValue && reroll is { } rlow && !rerollAffordable)
                reason = $"Low page value, but reroll ({FormatNumber(rlow)} tribute) is not affordable after actions/reserve ({FormatNumber(tributeAfter)} tribute, reserve {FormatNumber(reserve)}).";
            else if (lowValue)
                reason = "Low page value, but reroll is not available.";
            else if (reroll is { } rkeep)
                reason = $"Taken value {FormatNumber(totalTaken)} ex meets the reroll benchmark ({FormatNumber(rkeep * minDensity)} ex for {FormatNumber(rkeep)} tribute at {FormatNumber(minDensity)} ex/tribute).";
            else
                reason = "Reroll cost not provided; no reroll comparison.";
            if (rerolls == 0) reason += " No rerolls remaining.";
        }

        var leftover = Math.Max(0, tributeAfter - reserve);
        if (leftover < Epsilon) leftover = 0;
        var offerLeftover = !pending && !recommendReroll && leftover > 0;

        var decisions = new List<RitualRewardDecision>(states.Count);
        foreach (var s in states.OrderBy(s => s.Index))
        {
            var affordable = s.CostKnown && (s.Cost!.Value <= 0 || Le(s.Cost.Value, startTribute));
            var fitsReserve = s.CostKnown && (s.Cost!.Value <= 0 || Le(s.Cost.Value, startTribute - reserve));
            double? valuePerTribute = s.ValueKnown && s.CostKnown && s.Cost!.Value > 0 && s.Value is { } v
                ? v / s.Cost.Value
                : null;
            decisions.Add(new RitualRewardDecision(
                s.Slot, s.Name, s.Stack, s.Action ?? RitualRewardAction.Pass, s.Reason,
                s.Value, s.Cost, s.Defer, valuePerTribute, affordable, fitsReserve, s.Valuable,
                s.CostKnown && !finalPage && s.Defer.HasValue));
        }

        return new RitualPagePlan(
            finalPage, startTribute, reserve, tributeAfter, totalTaken,
            reroll, rerolls, rerollAffordable, lowValue, recommendReroll,
            banner, reason, tributeAfterReroll, offerLeftover, leftover, warning, decisions);
    }

    private static string DeferFailure(OfferState s, bool finalPage)
    {
        if (!s.Valuable) return "";
        if (finalPage) return "; final page cannot defer";
        if (s.Defer is null) return "; defer cost not provided";
        return $"; defer cost {FormatNumber(s.Defer.Value)} is not affordable";
    }

    private static double FiniteNonNegative(double value, double fallback) =>
        double.IsFinite(value) && value >= 0 ? value : fallback;

    private static string FormatNumber(double value) =>
        double.IsFinite(value) ? value.ToString("0.####", CultureInfo.InvariantCulture) : "—";

    private sealed class OfferState
    {
        public OfferState(int index, int slot, string name, int stack, double? value, double? cost, double? defer)
        {
            Index = index; Slot = slot; Name = name; Stack = stack;
            Value = value; Cost = cost; Defer = defer;
        }

        public int Index { get; }
        public int Slot { get; }
        public string Name { get; }
        public int Stack { get; }
        public double? Value { get; }
        public double? Cost { get; }
        public double? Defer { get; }
        public bool ValueKnown => Value.HasValue;
        public bool CostKnown => Cost.HasValue;
        public double Density { get; set; }
        public bool Good { get; set; }
        public bool Valuable { get; set; }
        public RitualRewardAction? Action { get; set; }
        public string Reason { get; set; } = "";
    }
}
