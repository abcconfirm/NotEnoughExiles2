using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;

internal static class RitualAdvisorTests
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private static bool Near(double? actual, double expected, double eps = 1e-6) =>
        actual.HasValue && Math.Abs(actual.Value - expected) <= eps;

    private static RitualRewardDecision Decision(RitualPagePlan plan, int slot) =>
        plan.Rewards.Single(r => r.Slot == slot);

    public static void Run()
    {
        var cfg = new RitualAdvisorConfig();
        Check(Near(cfg.ReserveTribute, 1200) && cfg.MinValuePerTributeEx > 0 && cfg.ValuableMinEx > 0,
            "Ritual advisor defaults document the reserve and thresholds");
        var settings = new RitualAdvisorSettings();
        Check(!settings.Enabled && Near(settings.ReserveTribute, 1200),
            "Ritual advisor is experimental and disabled by default");

        // Stack-aware pricing: unit price × stack count, matching the overlay's stack-total labels.
        Check(Near(RitualAdvisor.StackTotal(2.5, 3), 7.5) && Near(RitualAdvisor.StackTotal(2.5, 0), 2.5),
            "Ritual stack pricing uses unit price times stack count");
        var stack = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Stacked Unique", RitualAdvisor.StackTotal(2.0, 4), 800, Stack: 4)],
            3000, null, null, false);
        var stackDecision = Decision(stack, 0);
        Check(stackDecision.Action == RitualRewardAction.Take && Near(stackDecision.ValueEx, 8) &&
              Near(stackDecision.ValuePerTribute, 0.01) && Near(stack.TributeAfterActions, 2200) &&
              stackDecision.Stack == 4,
            "Stack-aware value is planned as a good affordable Take");

        // Affordable take keeps the reserve; free reward is also a Take.
        var take = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1000)],
            3000, 500, 2, false);
        var takeDecision = Decision(take, 0);
        Check(takeDecision.Action == RitualRewardAction.Take && takeDecision.Affordable && takeDecision.FitsReserve &&
              Near(take.TributeAfterActions, 2000) && Near(take.ReserveTribute, 1200) &&
              Near(take.TotalTakenValueEx, 10) && string.IsNullOrEmpty(take.Warning),
            "Affordable good-ratio reward is taken while keeping the reserve");
        var free = RitualAdvisor.Plan([new RitualRewardOffer(0, "Free", 2, 0)], 0, null, null, false);
        Check(Decision(free, 0).Action == RitualRewardAction.Take && Near(free.TributeAfterActions, 0) &&
              Decision(free, 0).ValuePerTribute is null,
            "Zero-cost reward is a free Take and emits no infinite ratio");

        // Valuable expensive item that is unaffordable now defers when the defer cost fits.
        var unaffordable = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Expensive", 20, 3000, 200)],
            2000, null, null, false);
        var unaffordableDecision = Decision(unaffordable, 0);
        Check(unaffordableDecision.Action == RitualRewardAction.Defer &&
              unaffordableDecision.Reason.Contains("unaffordable", StringComparison.OrdinalIgnoreCase) &&
              Near(unaffordable.TributeAfterActions, 1800) && string.IsNullOrEmpty(unaffordable.Warning),
            "Valuable unaffordable reward defers for its defer cost within budget");

        // Reserve-breaking valuable reward defers; paying the defer cost dips into reserve and warns.
        var reserveBreak = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Reserve Breaker", 20, 1500, 900)],
            2000, null, null, false);
        var reserveDecision = Decision(reserveBreak, 0);
        Check(reserveDecision.Action == RitualRewardAction.Defer &&
              reserveDecision.Reason.Contains("reserve", StringComparison.OrdinalIgnoreCase) &&
              Near(reserveBreak.TributeAfterActions, 1100) &&
              reserveBreak.Warning is { } warning && warning.Contains("shortfall", StringComparison.OrdinalIgnoreCase),
            "Reserve-breaking valuable reward defers and warns about future defer shortfall");

        // Single budget: best ratio taken, next good reward blocked by budget defers from the same balance.
        var single = RitualAdvisor.Plan(
            [
                new RitualRewardOffer(0, "First", 10, 700, 100),
                new RitualRewardOffer(1, "Second", 10, 700, 100),
            ],
            2000, null, null, false);
        Check(Decision(single, 0).Action == RitualRewardAction.Take &&
              Decision(single, 1).Action == RitualRewardAction.Defer &&
              Near(single.TributeAfterActions, 1200) && string.IsNullOrEmpty(single.Warning),
            "Single budget takes the best ratio first and defers a valuable blocked reward");

        // Low page value relative to reroll, affordable after actions/reserve, shows post-reroll tribute.
        var reroll = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Low Ratio", 1, 1000)],
            5000, 500, 2, false);
        Check(Decision(reroll, 0).Action == RitualRewardAction.Pass &&
              reroll.LowValueForReroll && reroll.RerollAffordable && reroll.RecommendReroll &&
              reroll.Banner == "Reroll" && Near(reroll.TributeAfterReroll, 4500) && !reroll.OfferLeftoverToKing,
            "Low-value page recommends reroll and shows tribute after reroll");

        // Reroll blocked by reserve leaves leftover tribute for the King's Audience.
        var blockedReroll = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Low Ratio", 1, 1000)],
            1500, 500, 1, false);
        Check(!blockedReroll.RecommendReroll && blockedReroll.Banner == "Keep" &&
              blockedReroll.LowValueForReroll && !blockedReroll.RerollAffordable &&
              blockedReroll.OfferLeftoverToKing && Near(blockedReroll.LeftoverForKing, 300),
            "Reroll that breaks reserve is declined and leftover reserve-excess is offered to the King");

        // Good page value keeps; leftover above reserve is offered to the King when reroll is not useful.
        var keepLeftover = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1000)],
            3000, 400, 1, false);
        Check(Decision(keepLeftover, 0).Action == RitualRewardAction.Take &&
              !keepLeftover.LowValueForReroll && !keepLeftover.RecommendReroll &&
              keepLeftover.Banner == "Keep" && keepLeftover.OfferLeftoverToKing &&
              Near(keepLeftover.LeftoverForKing, 800),
            "Keep page offers leftover above reserve to the King for Audience");

        // Zero/low tribute: unaffordable and defer cannot assume missing money; warns about shortfall.
        var zero = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Costly", 10, 500, 50)],
            0, 500, 1, false);
        Check(Decision(zero, 0).Action == RitualRewardAction.Pass &&
              Decision(zero, 0).Reason.Contains("unaffordable", StringComparison.OrdinalIgnoreCase) &&
              Near(zero.TributeAfterActions, 0) && zero.Warning != null &&
              zero.Warning.Contains("shortfall", StringComparison.OrdinalIgnoreCase) &&
              !zero.RecommendReroll && !zero.OfferLeftoverToKing,
            "Zero tribute passes unaffordable rewards and warns about reserve shortfall");
        var low = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Costly", 10, 500, 50)],
            100, 500, 1, false);
        Check(Decision(low, 0).Action == RitualRewardAction.Defer && Near(low.TributeAfterActions, 50) &&
              low.Warning != null,
            "Low tribute can still defer when the defer cost fits, with a shortfall warning");

        // Final page / no defer risk ignores the reserve and refuses deferral.
        var finalPage = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1500)],
            2500, 500, 0, true);
        Check(Near(finalPage.ReserveTribute, 0) && Decision(finalPage, 0).Action == RitualRewardAction.Take &&
              Near(finalPage.TributeAfterActions, 1000) && string.IsNullOrEmpty(finalPage.Warning),
            "Final page ignores the reserve and takes an otherwise reserve-breaking reward");
        var finalUnaffordable = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Expensive", 20, 3000, 100)],
            2000, null, null, true);
        Check(Decision(finalUnaffordable, 0).Action == RitualRewardAction.Pass &&
              Decision(finalUnaffordable, 0).Reason.Contains("final page", StringComparison.OrdinalIgnoreCase),
            "Final page cannot defer an unaffordable valuable reward");

        // Unknown costs/values never get guessed; manual fallback inputs unlock the plan.
        var unknownCost = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Mystery", 10, null, 50)], 2000, null, null, false);
        Check(Decision(unknownCost, 0).Action == RitualRewardAction.Pass &&
              Decision(unknownCost, 0).Reason.Contains("Tribute cost", StringComparison.OrdinalIgnoreCase),
            "Missing manual tribute cost is passed without assuming a cost");
        var unknownValue = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Mystery", null, 500, 50)], 2000, null, null, false);
        Check(Decision(unknownValue, 0).Action == RitualRewardAction.Pass &&
              Decision(unknownValue, 0).Reason.Contains("Market value", StringComparison.OrdinalIgnoreCase),
            "Unknown market value is passed without assuming a price");
        var missingDefer = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Expensive", 20, 3000, null)], 2000, null, null, false);
        Check(Decision(missingDefer, 0).Action == RitualRewardAction.Pass &&
              Decision(missingDefer, 0).Reason.Contains("defer cost", StringComparison.OrdinalIgnoreCase),
            "Valuable unaffordable reward without a manual defer cost is passed, not deferred");
        var manual = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Mystery", 10, 500, 50)], 3000, null, null, false);
        Check(Decision(manual, 0).Action == RitualRewardAction.Take &&
              Near(manual.TributeAfterActions, 2500),
            "Manual fallback cost and value enable a Take");
        var lowRatio = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Meh", 5, 3000)], 10000, null, null, false);
        Check(Decision(lowRatio, 0).Action == RitualRewardAction.Pass &&
              Decision(lowRatio, 0).Reason.Contains("Below minimum", StringComparison.OrdinalIgnoreCase) &&
              Decision(lowRatio, 0).Affordable && Decision(lowRatio, 0).FitsReserve,
            "Affordable low-ratio reward is passed rather than deferred");

        // Configurable reserve/thresholds.
        var custom = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1500)],
            2000, null, null, false,
            new RitualAdvisorConfig(ReserveTribute: 0, MinValuePerTributeEx: 0.02, ValuableMinEx: 5));
        Check(Decision(custom, 0).Action == RitualRewardAction.Pass &&
              Decision(custom, 0).Reason.Contains("Below minimum", StringComparison.OrdinalIgnoreCase),
            "Configured value-per-tribute threshold rejects lower-ratio rewards");
        var noReserve = RitualAdvisor.Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1500)],
            2000, null, null, false,
            new RitualAdvisorConfig(ReserveTribute: 0));
        Check(Decision(noReserve, 0).Action == RitualRewardAction.Take &&
              Near(noReserve.TributeAfterActions, 500),
            "Configured zero reserve allows spending the otherwise reserved tribute");

        // Missing defer fees on a valuable blocked reward hold reroll/King advice until they are read.
        var pendingFee = RitualAdvisor.Plan(
            [
                new RitualRewardOffer(0, "Valuable Blocked", 20, 4000, null),
                new RitualRewardOffer(1, "Low", 0.1, 100),
            ],
            1500, 500, 2, false);
        Check(Decision(pendingFee, 0).Action == RitualRewardAction.Pass &&
              Decision(pendingFee, 0).Reason.Contains("defer cost not provided", StringComparison.OrdinalIgnoreCase) &&
              !pendingFee.RecommendReroll && !pendingFee.OfferLeftoverToKing && pendingFee.Banner == "Keep" &&
              pendingFee.Reason.Contains("Defer", StringComparison.OrdinalIgnoreCase),
            "Unknown defer fee holds reroll and leftover advice on a valuable blocked reward");
        var knownFee = RitualAdvisor.Plan(
            [
                new RitualRewardOffer(0, "Valuable Blocked", 20, 4000, 100),
                new RitualRewardOffer(1, "Low", 0.1, 100),
            ],
            1500, 500, 2, false);
        Check(Decision(knownFee, 0).Action == RitualRewardAction.Defer &&
              Near(knownFee.TributeAfterActions, 1400) && knownFee.Banner == "Keep" &&
              knownFee.OfferLeftoverToKing && Near(knownFee.LeftoverForKing, 200) &&
              !knownFee.Reason.Contains("Open Defer", StringComparison.OrdinalIgnoreCase),
            "Known defer fee defers the valuable reward and releases the page advice");

        // Live-read text/offer decoding and fee merging (fixtures mirror captured live values).
        Check(RitualTribute.ParseAmount("3.501 Tribute") == 3501 &&
              RitualTribute.ParseAmount("1,000 Tribute") == 1000 &&
              RitualTribute.ParseAmount("1 000 Tribute") == 1000 &&
              RitualTribute.ParseAmount("3501 Tribute") == 3501 &&
              RitualTribute.ParseAmount("Reroll Cost: 1,000 Tribute", reroll: true) == 1000 &&
              RitualTribute.ParseAmount("Reroll\nCost: 1,000 Tribute", reroll: true) == 1000,
            "Tribute labels parse locale separators for balance and reroll cost");
        Check(RitualTribute.ParseAmount("1,000") is null &&
              RitualTribute.ParseAmount("Reroll Cost: 1,000 Tribute") is null &&
              RitualTribute.ParseAmount("Tribute") is null &&
              RitualTribute.ParseAmount("Reroll Cost: Tribute", reroll: true) is null &&
              RitualTribute.ParseAmount("999999999999 Tribute") is null,
            "Non-amount and out-of-range tribute text returns null");

        static byte[] OfferBytes(int cost, int copy, int original, byte mode)
        {
            var b = new byte[10];
            BitConverter.GetBytes(cost).CopyTo(b, 0);
            BitConverter.GetBytes((ushort)copy).CopyTo(b, 4);
            BitConverter.GetBytes((ushort)original).CopyTo(b, 6);
            b[9] = mode;
            return b;
        }
        var buyOk = RitualOffer.TryDecode(OfferBytes(1800, 1800, 1800, 0), out var buy);
        var feeOk = RitualOffer.TryDecode(OfferBytes(90, 90, 1800, 1), out var fee);
        Check(buyOk && buy == new RitualOffer(1800, 1800, false) &&
              feeOk && fee == new RitualOffer(90, 1800, true),
            "Offer bytes decode purchase and defer prices");
        Check(!RitualOffer.TryDecode(OfferBytes(1800, 1800, 1800, 2), out _) &&
              !RitualOffer.TryDecode(OfferBytes(0, 0, 1800, 0), out _) &&
              !RitualOffer.TryDecode(OfferBytes(1800, 1800, 0, 0), out _) &&
              !RitualOffer.TryDecode(OfferBytes(1800, 1799, 1800, 0), out _) &&
              !RitualOffer.TryDecode(new byte[9], out _),
            "Invalid offer layouts and modes are rejected");
        var merged = fee.Merge(buy.Merge(default));
        Check(merged.Purchase == 1800 && merged.Defer == 90 &&
              buy.Merge(merged) == merged && fee.Merge(merged) == merged,
            "Mode switches keep purchase price and defer fee separately for the same reward");
    }
}
