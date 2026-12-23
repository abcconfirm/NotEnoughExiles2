using System.Globalization;

namespace NotEnoughExiles2.Core.Game;

/// <summary>
/// Configurable thresholds for <see cref="RitualAdvisor"/>. The advisor itself is pure: it never reads
/// memory, prices or game state and never sends input.
/// <list type="bullet">
/// <item><b>ReserveTribute</b> (default 1000): tribute to keep after buying and rerolling, so a late
/// Headhunter or Mageblood can still be deferred. It never blocks those two or an affordable defer fee, and
/// it is ignored once no rerolls remain because leftover tribute is lost with the map.</item>
/// <item><b>MinValuePerTributeEx</b> (default 0.005 Ex/tribute): minimum market value per tribute for a
/// reward to be considered a good Take.</item>
/// <item><b>MinValueEx</b> / <b>MinUniqueEx</b> (default 30 / 100 Ex): rewards below these stack totals are
/// ignored. Headhunter and Mageblood are never ignored.</item>
/// <item><b>ValuableMinEx</b> (default 5 Ex): minimum absolute market value for an unaffordable or
/// reserve-breaking reward to be worth deferring.</item>
/// </list>
/// </summary>
public sealed record RitualAdvisorConfig(
    double ReserveTribute = 1000,
    double MinValuePerTributeEx = 0.005,
    double ValuableMinEx = 5,
    double MinValueEx = 30,
    double MinUniqueEx = 100)
{
    public double MinimumFor(bool unique) => unique ? MinUniqueEx : MinValueEx;
}

public enum RitualRewardAction
{
    Take = 0,
    Defer = 1,
    Pass = 2,
    Check = 3,
}

/// <summary>One reward on the current Ritual tribute-shop page. Values/costs are nullable so unknown data
/// is never guessed. <see cref="ValueEx"/> is the stack total in Exalted; <see cref="TributeCost"/> and
/// <see cref="DeferCost"/> are the total tribute amounts for the reward stack. <see cref="LowConfidence"/>
/// and <see cref="StaleQuote"/> force a CHECK decision instead of a confident spend/pass.</summary>
public readonly record struct RitualRewardOffer(
    int Slot,
    string Name,
    double? ValueEx,
    double? TributeCost,
    double? DeferCost = null,
    int Stack = 1,
    bool LowConfidence = false,
    bool StaleQuote = false,
    double MinimumValueEx = 0,
    bool Chase = false);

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
    bool DeferAvailable,
    bool Chase = false);

public sealed record RitualPagePlan(
    double? TributeBefore,
    double ReserveTribute,
    double? TributeAfterActions,
    double TotalTakenValueEx,
    double? RerollCost,
    int? RerollsRemaining,
    bool RerollAffordable,
    bool RecommendReroll,
    string Banner,
    string Reason,
    double? TributeAfterReroll,
    string? Warning,
    IReadOnlyList<RitualRewardDecision> Rewards);

/// <summary>One live reward read from the open Ritual tribute shop, priced by stack total.</summary>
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

/// <summary>Live shop snapshot published in <c>RadarState</c> and consumed by the overlay. The world
/// thread builds the immutable <see cref="Plan"/> from this same coherent read; no browser or network
/// request is needed. <see cref="PageKey"/> changes when the reward grid or balance/reroll state
/// changes, and <see cref="CapturedUtc"/>/<see cref="StaleQuotes"/> let consumers drop stale data.</summary>
public sealed record RitualShopSnapshot(
    string PageKey,
    IReadOnlyList<RitualShopReward> Rewards,
    int? Balance,
    int? RerollCost,
    int? RerollsRemaining,
    RitualPagePlan? Plan = null,
    uint AreaHash = 0,
    bool StaleQuotes = false,
    DateTime CapturedUtc = default);

/// <summary>
/// Pure Ritual Reward Advisor. Plans against ONE tribute budget. Unknown prices/costs, low-confidence or
/// stale quotes and unknown defer fees on valuable blocked rewards produce CHECK rather than Pass or a
/// confident spend. Headhunter and Mageblood get the budget first: take, else defer, and never reroll past
/// one that is still unresolved. Zero or unknown rerolls
/// never produce a reroll recommendation, and zero rerolls does not imply that deferral is impossible.
/// Unknown defer fees are never fabricated; the reason hints <see cref="CheckFeesHint"/> instead.
/// </summary>
public static class RitualAdvisor
{
    private const double Epsilon = 1e-9;
    public const string CheckFeesHint = "Open Defer to check fees";

    /// <summary>The belts Ritual is farmed for. Uses the English market name or the art name.</summary>
    public static bool IsChase(string? name) =>
        string.Equals(name, "Headhunter", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, "Mageblood", StringComparison.OrdinalIgnoreCase);

    /// <summary>Stack-aware total value: unit Exalted × stack count (at least 1).</summary>
    public static double StackTotal(double unitValueEx, int stack) =>
        (double.IsFinite(unitValueEx) && unitValueEx > 0 ? unitValueEx : 0) * Math.Max(1, stack);

    /// <summary>Stable fingerprint for the open Ritual shop page (area + ordered reward grid). Changes when
    /// rewards appear/disappear, are rerolled, or costs/balance/rerolls change, so stale page data is rejected.</summary>
    public static string BuildPageKey(uint areaHash, IReadOnlyList<Poe2Live.RitualReward> rewards, RitualTribute tribute)
    {
        ulong h = 14695981039346656037UL;
        void Mix(string? s)
        {
            if (!string.IsNullOrEmpty(s))
                foreach (var ch in s)
                {
                    h ^= (byte)ch; h *= 1099511628211UL;
                    h ^= (byte)(ch >> 8); h *= 1099511628211UL;
                }
            h ^= 0x1F; h *= 1099511628211UL;
        }
        Mix(areaHash.ToString(CultureInfo.InvariantCulture));
        Mix($"{tribute.Balance}/{tribute.RerollCost}/{tribute.RerollsRemaining}");
        foreach (var r in rewards)
        {
            Mix($"{r.TributeCost}/{r.DeferCost}");
            Mix(r.Name);
            Mix(r.Art);
            Mix(r.Stack.ToString(CultureInfo.InvariantCulture));
            Mix(r.Rarity.ToString());
            Mix(r.Identified ? "1" : "0");
        }
        return h.ToString("X16", CultureInfo.InvariantCulture);
    }

    /// <summary>Plan directly from a live shop reward grid and its page-level values.</summary>
    public static RitualPagePlan PlanShop(
        IReadOnlyList<RitualShopReward> rewards,
        int? balance,
        int? rerollCost,
        int? rerollsRemaining,
        bool staleQuotes,
        RitualAdvisorConfig? config = null)
    {
        config ??= new RitualAdvisorConfig();
        var offers = new List<RitualRewardOffer>(rewards?.Count ?? 0);
        if (rewards != null)
            foreach (var r in rewards)
            {
                var unique = string.Equals(r.Rarity, nameof(Poe2Live.Rarity.Unique), StringComparison.OrdinalIgnoreCase);
                offers.Add(new RitualRewardOffer(r.Slot, r.Name, r.TotalValueEx, r.TributeCost, r.DeferCost,
                    r.Stack, r.LowConfidence, staleQuotes, config.MinimumFor(unique), unique && IsChase(r.Name)));
            }
        return Plan(offers, balance, rerollCost, rerollsRemaining, config);
    }

    public static RitualPagePlan Plan(
        IReadOnlyList<RitualRewardOffer> offers,
        double? tribute,
        double? rerollCost,
        int? rerollsRemaining,
        RitualAdvisorConfig? config = null)
    {
        config ??= new RitualAdvisorConfig();
        var minDensity = FiniteNonNegative(config.MinValuePerTributeEx, 0.005);
        var valuableMin = FiniteNonNegative(config.ValuableMinEx, 5);
        var startTribute = tribute is { } tv && double.IsFinite(tv) && tv >= 0 ? tv : (double?)null;
        var reroll = rerollCost is { } rc && double.IsFinite(rc) && rc >= 0 ? rc : (double?)null;
        int? rerolls = rerollsRemaining is { } rr ? Math.Max(0, rr) : null;
        // Leftover tribute is lost with the map, so the last page may spend everything.
        var reserve = rerolls == 0 ? 0 : FiniteNonNegative(config.ReserveTribute, 0);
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
            states.Add(new OfferState(i, o.Slot, name, stack, value, cost, defer, o.LowConfidence, o.StaleQuote, o.Chase));
        }

        var balance = startTribute ?? 0;
        bool Le(double a, double b) => a <= b + Epsilon;
        bool Affordable(double cost) => cost <= 0 || Le(cost, balance);
        bool FitsReserve(double cost) => cost <= 0 || Le(cost, balance - reserve);

        // Chase belts first, regardless of price data, ratio or reserve.
        OfferState? unresolvedChase = null;
        foreach (var s in states.Where(s => s.Chase && startTribute is not null).OrderByDescending(s => s.Value ?? 0))
        {
            s.Valuable = true;
            if (s.Cost is { } buy && Affordable(buy))
            {
                s.Action = RitualRewardAction.Take;
                s.Reason = "Chase unique: take it before anything else";
                balance -= buy;
            }
            else if (s.CostKnown && s.Defer is { } fee && Le(fee, balance))
            {
                s.Action = RitualRewardAction.Defer;
                s.Reason = $"Chase unique: defer for {FormatNumber(fee)} tribute, never reroll past it";
                balance -= fee;
            }
            else
            {
                s.Action = RitualRewardAction.Check;
                s.Reason = !s.CostKnown ? "Chase unique: tribute cost unknown"
                    : s.Defer is null ? $"Chase unique: {CheckFeesHint}"
                    : $"Chase unique: earn {FormatNumber(s.Defer.Value - balance)} more tribute to defer it";
                unresolvedChase ??= s;
            }
        }

        foreach (var s in states.Where(s => s.Action is null))
        {
            if (unresolvedChase is not null)
            {
                s.Action = RitualRewardAction.Pass;
                s.Reason = $"Keep tribute for {unresolvedChase.Name}";
                continue;
            }
            if (startTribute is null)
            {
                s.Action = RitualRewardAction.Check;
                s.Reason = "Tribute balance unknown";
                continue;
            }
            // Filter cheap stack totals first so they never add CHECK noise or block a reroll.
            var minimum = inputs[s.Index].MinimumValueEx;
            if (s.Value is { } total && total < minimum)
            {
                s.Action = RitualRewardAction.Pass;
                s.Reason = $"Below {FormatNumber(minimum)} Ex minimum";
                continue;
            }
            if (s.StaleQuote)
            {
                s.Action = RitualRewardAction.Check;
                s.Reason = "Stale market quote";
                continue;
            }
            if (s.LowConfidence)
            {
                s.Action = RitualRewardAction.Check;
                s.Reason = "Low-confidence market quote";
                continue;
            }
            if (!s.CostKnown && !s.ValueKnown)
            {
                s.Action = RitualRewardAction.Check;
                s.Reason = "Tribute cost and market value unknown";
                continue;
            }
            if (!s.CostKnown)
            {
                s.Action = RitualRewardAction.Check;
                s.Reason = "Tribute cost unknown";
                continue;
            }
            if (!s.ValueKnown)
            {
                s.Action = RitualRewardAction.Check;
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

        // Phase 1: good-ratio rewards that fit the preferred reserve, best value per tribute first.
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
                : $"Good value per tribute ({FormatNumber(s.Value!.Value / cost)} ex/tribute) and affordable"
                  + (reserve > 0 ? $" while keeping the preferred {FormatNumber(reserve)} reserve" : "");
            balance -= cost;
        }

        // Phase 2: defer valuable blocked rewards (paying the defer cost from the same budget), otherwise
        // explain the pass or ask for the defer fee. Processed in slot order for a deterministic plan.
        foreach (var s in states.Where(s => s.Action is null).OrderBy(s => s.Slot).ThenBy(s => s.Index))
        {
            var cost = s.Cost!.Value;
            var value = s.Value!.Value;
            var affordableNow = Affordable(cost);
            var fitsReserveNow = FitsReserve(cost);

            if (s.Good)
            {
                if (s.Valuable)
                {
                    if (s.Defer is { } deferCost)
                    {
                        if (Le(deferCost, balance))
                        {
                            s.Action = RitualRewardAction.Defer;
                            s.Reason = affordableNow
                                ? $"Valuable ({FormatNumber(value)} ex) but would dip below the preferred {FormatNumber(reserve)} reserve; defer for {FormatNumber(deferCost)} tribute"
                                : $"Valuable ({FormatNumber(value)} ex) but unaffordable ({FormatNumber(cost)} > {FormatNumber(balance)} tribute); defer for {FormatNumber(deferCost)} tribute";
                            balance -= deferCost;
                            continue;
                        }
                    }
                    else
                    {
                        s.Action = RitualRewardAction.Check;
                        s.Reason = (affordableNow
                                ? $"Valuable ({FormatNumber(value)} ex) but would dip below the preferred {FormatNumber(reserve)} reserve"
                                : $"Valuable ({FormatNumber(value)} ex) but unaffordable ({FormatNumber(cost)} > {FormatNumber(balance)} tribute)")
                            + $"; {CheckFeesHint}";
                        continue;
                    }
                }
                s.Action = RitualRewardAction.Pass;
                if (!affordableNow)
                    s.Reason = $"Unaffordable ({FormatNumber(cost)} > {FormatNumber(balance)} tribute){DeferFailure(s)}";
                else if (!fitsReserveNow)
                    s.Reason = $"Would dip below the preferred {FormatNumber(reserve)} reserve{DeferFailure(s)}";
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
            if (s.Valuable)
            {
                if (s.Defer is { } deferCost2)
                {
                    if (Le(deferCost2, balance))
                    {
                        s.Action = RitualRewardAction.Defer;
                        s.Reason = affordableNow
                            ? $"Valuable ({FormatNumber(value)} ex) but below minimum ratio and would dip below the preferred {FormatNumber(reserve)} reserve; defer for {FormatNumber(deferCost2)} tribute"
                            : $"Valuable ({FormatNumber(value)} ex) but unaffordable ({FormatNumber(cost)} tribute) and below minimum ratio; defer for {FormatNumber(deferCost2)} tribute";
                        balance -= deferCost2;
                        continue;
                    }
                }
                else
                {
                    s.Action = RitualRewardAction.Check;
                    s.Reason = (affordableNow
                            ? $"{lowReason} and would dip below the preferred {FormatNumber(reserve)} reserve"
                            : $"{lowReason} and unaffordable")
                        + $"; {CheckFeesHint}";
                    continue;
                }
            }
            s.Action = RitualRewardAction.Pass;
            s.Reason = affordableNow
                ? $"{lowReason} and would dip below the preferred {FormatNumber(reserve)} reserve{DeferFailure(s)}"
                : $"{lowReason} and unaffordable{DeferFailure(s)}";
        }

        double? tributeAfter = startTribute is null ? null : Math.Max(0, balance);
        if (tributeAfter is { } ta && ta < Epsilon) tributeAfter = 0;
        var totalTaken = 0.0;
        foreach (var s in states)
        {
            if (s.Action == RitualRewardAction.Take && s.Value is { } v) totalTaken += v;
        }

        var checkReasons = states.Where(s => s.Action == RitualRewardAction.Check).Select(s => s.Reason).ToList();
        var anyCheck = checkReasons.Count > 0;
        var feeCheck = checkReasons.Any(r => r.Contains(CheckFeesHint, StringComparison.OrdinalIgnoreCase));
        var staleCheck = checkReasons.Any(r => r.Contains("Stale", StringComparison.OrdinalIgnoreCase));
        var lowConfCheck = checkReasons.Any(r => r.Contains("Low-confidence", StringComparison.OrdinalIgnoreCase));

        string? warning = null;
        if (tributeAfter is { } after && reserve > 0 && after < reserve - Epsilon)
            warning = $"Below preferred reserve: {FormatNumber(after)} tribute planned remaining vs {FormatNumber(reserve)} preferred reserve.";

        var availableAfterReserve = tributeAfter is { } afterR ? Math.Max(0, afterR - reserve) : 0;
        var rerollAffordable = reroll is { } rcheck && tributeAfter is { } afterRr && Le(rcheck, availableAfterReserve) && Le(rcheck, afterRr);
        // Once this page's picks are paid for, every further page above the reserve is another chance.
        // Unknown (null) and zero rerolls never enable a reroll recommendation; neither does unknown data.
        var recommendReroll = !anyCheck && rerollAffordable && rerolls is > 0;
        double? tributeAfterReroll = recommendReroll && tributeAfter is { } afterRer && reroll is { } rrCost
            ? Math.Max(0, afterRer - rrCost) : null;

        string banner;
        string reason;
        if (anyCheck)
        {
            banner = "Check";
            if (unresolvedChase is not null) reason = $"{unresolvedChase.Name}: {unresolvedChase.Reason}. Do not reroll.";
            else if (staleCheck) reason = "Stale market quote; check flagged rewards before rerolling.";
            else if (feeCheck) reason = $"{CheckFeesHint} before rerolling.";
            else if (lowConfCheck) reason = "Low-confidence market quote; check flagged rewards before rerolling.";
            else if (checkReasons.Any(r => r.Contains("Tribute balance", StringComparison.OrdinalIgnoreCase)))
                reason = "Tribute balance unknown; planning held for CHECK.";
            else reason = "Check flagged rewards before rerolling.";
            if (rerolls is null) reason += " Rerolls remaining unknown.";
        }
        else if (rerolls is null)
        {
            banner = "Check";
            reason = "Rerolls remaining unknown; no reroll recommendation.";
        }
        else if (rerolls > 0 && reroll is null)
        {
            banner = "Check";
            reason = "Reroll cost unknown; no confident reroll recommendation.";
        }
        else if (recommendReroll)
        {
            banner = "Reroll";
            reason = $"Take and defer the marked rewards, then reroll for {FormatNumber(reroll!.Value)} tribute; {FormatNumber(tributeAfterReroll ?? 0)} tribute remains after reroll (preferred reserve {FormatNumber(reserve)}).";
        }
        else
        {
            banner = "Keep";
            reason = rerolls == 0
                ? "No rerolls remaining."
                : $"Reroll ({FormatNumber(reroll!.Value)} tribute) is not affordable after actions/preferred reserve ({FormatNumber(tributeAfter ?? 0)} tribute, preferred reserve {FormatNumber(reserve)}).";
        }

        var decisions = new List<RitualRewardDecision>(states.Count);
        foreach (var s in states.OrderBy(s => s.Index))
        {
            var hasBalance = startTribute is not null;
            var affordable = hasBalance && s.CostKnown && (s.Cost!.Value <= 0 || Le(s.Cost.Value, startTribute!.Value));
            var fitsReserve = hasBalance && s.CostKnown && (s.Cost!.Value <= 0 || Le(s.Cost.Value, startTribute!.Value - reserve));
            double? valuePerTribute = s.ValueKnown && s.CostKnown && s.Cost!.Value > 0 && s.Value is { } v
                ? v / s.Cost.Value
                : null;
            decisions.Add(new RitualRewardDecision(
                s.Slot, s.Name, s.Stack, s.Action ?? RitualRewardAction.Pass, s.Reason,
                s.Value, s.Cost, s.Defer, valuePerTribute, affordable, fitsReserve, s.Valuable,
                s.CostKnown && s.Defer.HasValue, s.Chase));
        }

        return new RitualPagePlan(
            startTribute, reserve, tributeAfter, totalTaken,
            reroll, rerolls, rerollAffordable, recommendReroll,
            banner, reason, tributeAfterReroll, warning, decisions);
    }

    private static string DeferFailure(OfferState s)
    {
        if (!s.Valuable) return "";
        if (s.Defer is null) return $"; {CheckFeesHint}";
        return $"; defer cost {FormatNumber(s.Defer.Value)} is not affordable";
    }

    private static double FiniteNonNegative(double value, double fallback) =>
        double.IsFinite(value) && value >= 0 ? value : fallback;

    private static string FormatNumber(double value) =>
        double.IsFinite(value) ? value.ToString("0.####", CultureInfo.InvariantCulture) : "—";

    private sealed class OfferState
    {
        public OfferState(int index, int slot, string name, int stack, double? value, double? cost, double? defer,
            bool lowConfidence, bool staleQuote, bool chase)
        {
            Index = index; Slot = slot; Name = name; Stack = stack;
            Value = value; Cost = cost; Defer = defer;
            LowConfidence = lowConfidence; StaleQuote = staleQuote; Chase = chase;
        }

        public int Index { get; }
        public int Slot { get; }
        public string Name { get; }
        public int Stack { get; }
        public double? Value { get; }
        public double? Cost { get; }
        public double? Defer { get; }
        public bool LowConfidence { get; }
        public bool StaleQuote { get; }
        public bool Chase { get; }
        public bool ValueKnown => Value.HasValue;
        public bool CostKnown => Cost.HasValue;
        public double Density { get; set; }
        public bool Good { get; set; }
        public bool Valuable { get; set; }
        public RitualRewardAction? Action { get; set; }
        public string Reason { get; set; } = "";
    }
}
