using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Config;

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

    private static Poe2Live.RitualReward Reward(string name, string art, int stack = 1, int? cost = 100,
        int? defer = 10, float x = 0, float y = 0) =>
        new(Poe2Live.Rarity.Normal, art, name, true, x, y, 50, 50, stack, cost, defer);

    // Most fixtures test one rule at a time, so they start without a reserve.
    private static RitualPagePlan Plan(IReadOnlyList<RitualRewardOffer> offers, double? tribute, double? reroll,
        int? rerolls, RitualAdvisorConfig config = null) =>
        RitualAdvisor.Plan(offers, tribute, reroll, rerolls, config ?? new(ReserveTribute: 0));

    private static RitualPagePlan PlanShop(IReadOnlyList<RitualShopReward> rewards, int? balance, int? reroll,
        int? rerolls, bool staleQuotes) =>
        RitualAdvisor.PlanShop(rewards, balance, reroll, rerolls, staleQuotes, new(ReserveTribute: 0));

    public static void Run()
    {
        var cfg = new RitualAdvisorConfig();
        Check(cfg.ReserveTribute == 1000 && Near(cfg.MinValuePerTributeEx, 0.005) && Near(cfg.ValuableMinEx, 5) &&
              cfg.MinimumFor(unique: true) == 100 && cfg.MinimumFor(unique: false) == 30,
            "Ritual advisor defaults");
        var settings = new RitualAdvisorSettings();
        Check(!settings.Enabled && settings.ReserveTribute == cfg.ReserveTribute &&
              settings.MinValuePerTributeEx == cfg.MinValuePerTributeEx && settings.ValuableMinEx == cfg.ValuableMinEx &&
              settings.MinValueEx == cfg.MinValueEx && settings.MinUniqueEx == cfg.MinUniqueEx,
            "Ritual advisor is disabled by default and settings match the planner defaults");

        // Stack-aware pricing: unit price × stack count, matching the overlay's stack-total labels.
        Check(Near(RitualAdvisor.StackTotal(2.5, 3), 7.5) && Near(RitualAdvisor.StackTotal(2.5, 0), 2.5),
            "Ritual stack pricing uses unit price times stack count");
        var stack = Plan(
            [new RitualRewardOffer(0, "Stacked Unique", RitualAdvisor.StackTotal(2.0, 4), 800, Stack: 4)],
            3000, 500, 2);
        var stackDecision = Decision(stack, 0);
        Check(stackDecision.Action == RitualRewardAction.Take && Near(stackDecision.ValueEx, 8) &&
              Near(stackDecision.ValuePerTribute, 0.01) && Near(stack.TributeAfterActions, 2200) &&
              stackDecision.Stack == 4 && stack.Banner == "Reroll",
            "Stack-aware value is planned as a good affordable Take");

        // Affordable take keeps the optional reserve; free reward is also a Take.
        var take = Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1000)],
            3000, 500, 2);
        var takeDecision = Decision(take, 0);
        Check(takeDecision.Action == RitualRewardAction.Take && takeDecision.Affordable && takeDecision.FitsReserve &&
              Near(take.TributeAfterActions, 2000) && Near(take.ReserveTribute, 0) &&
              Near(take.TotalTakenValueEx, 10) && string.IsNullOrEmpty(take.Warning) &&
              !take.Reason.Contains("King", StringComparison.OrdinalIgnoreCase),
            "Affordable good-ratio reward is taken without an invented reserve or King recommendation");
        var free = Plan([new RitualRewardOffer(0, "Free", 2, 0)], 0, 500, 1);
        Check(Decision(free, 0).Action == RitualRewardAction.Take && Near(free.TributeAfterActions, 0) &&
              Decision(free, 0).ValuePerTribute is null,
            "Zero-cost reward is a free Take and emits no infinite ratio");

        // Valuable expensive item that is unaffordable now defers when the defer cost fits.
        var unaffordable = Plan(
            [new RitualRewardOffer(0, "Expensive", 20, 3000, 200)],
            2000, 5000, 2);
        var unaffordableDecision = Decision(unaffordable, 0);
        Check(unaffordableDecision.Action == RitualRewardAction.Defer &&
              unaffordableDecision.Reason.Contains("unaffordable", StringComparison.OrdinalIgnoreCase) &&
              Near(unaffordable.TributeAfterActions, 1800) && string.IsNullOrEmpty(unaffordable.Warning),
            "Valuable unaffordable reward defers for its defer cost within budget");

        // Configured reserve is a preference: a reserve-breaking valuable reward defers and the plan
        // warns when planned remaining falls below the preference.
        var reserveBreak = Plan(
            [new RitualRewardOffer(0, "Reserve Breaker", 20, 1500, 900)],
            2000, 5000, 2, new RitualAdvisorConfig(ReserveTribute: 1200));
        var reserveDecision = Decision(reserveBreak, 0);
        Check(reserveDecision.Action == RitualRewardAction.Defer &&
              reserveDecision.Reason.Contains("reserve", StringComparison.OrdinalIgnoreCase) &&
              Near(reserveBreak.TributeAfterActions, 1100) && Near(reserveBreak.ReserveTribute, 1200) &&
              reserveBreak.Warning is { } warning && warning.Contains("preferred reserve", StringComparison.OrdinalIgnoreCase),
            "Configured reserve preference defers a reserve-breaking valuable reward and warns below it");
        var reservePreferenceNotMandatory = Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1500)],
            2000, 500, 1);
        Check(Decision(reservePreferenceNotMandatory, 0).Action == RitualRewardAction.Take &&
              Near(reservePreferenceNotMandatory.ReserveTribute, 0) &&
              Near(reservePreferenceNotMandatory.TributeAfterActions, 500),
            "Default zero reserve preference allows spending the full balance without an invented mandatory reserve");

        // Single budget: best ratio taken, next good reward blocked by budget defers from the same balance.
        var single = Plan(
            [
                new RitualRewardOffer(0, "First", 10, 700, 100),
                new RitualRewardOffer(1, "Second", 10, 700, 100),
            ],
            2000, 500, 2, new RitualAdvisorConfig(ReserveTribute: 1200));
        Check(Decision(single, 0).Action == RitualRewardAction.Take &&
              Decision(single, 1).Action == RitualRewardAction.Defer &&
              Near(single.TributeAfterActions, 1200) && string.IsNullOrEmpty(single.Warning),
            "Single budget takes the best ratio first and defers a valuable blocked reward");

        // Low page value relative to reroll, affordable after actions, shows post-reroll tribute.
        var reroll = Plan(
            [new RitualRewardOffer(0, "Low Ratio", 1, 1000)],
            5000, 500, 2);
        Check(Decision(reroll, 0).Action == RitualRewardAction.Pass &&
              reroll.RerollAffordable && reroll.RecommendReroll &&
              reroll.Banner == "Reroll" && Near(reroll.TributeAfterReroll, 4500) &&
              !reroll.Reason.Contains("King", StringComparison.OrdinalIgnoreCase),
            "Low-value page recommends reroll with confirmed rerolls and shows tribute after reroll");
        var blockedReroll = Plan(
            [new RitualRewardOffer(0, "Low Ratio", 1, 1000)],
            1500, 500, 1, new RitualAdvisorConfig(ReserveTribute: 1200));
        Check(!blockedReroll.RecommendReroll && blockedReroll.Banner == "Keep" &&
              !blockedReroll.RerollAffordable &&
              Near(blockedReroll.TributeAfterActions, 1500),
            "Reroll that would exceed the preferred reserve is declined without inventing leftover rewards");

        // Zero / low tribute: unaffordable and defer cannot assume missing money.
        var zero = Plan(
            [new RitualRewardOffer(0, "Costly", 10, 500, 50)],
            0, 500, 0);
        Check(Decision(zero, 0).Action == RitualRewardAction.Pass &&
              Decision(zero, 0).Reason.Contains("unaffordable", StringComparison.OrdinalIgnoreCase) &&
              Near(zero.TributeAfterActions, 0) && !zero.RecommendReroll &&
              zero.Banner == "Keep" && zero.Reason.Contains("no rerolls remaining", StringComparison.OrdinalIgnoreCase),
            "Zero tribute passes unaffordable rewards with insufficient funds and no reroll");
        var zeroWithReserve = Plan(
            [new RitualRewardOffer(0, "Costly", 10, 500, 50)],
            0, 500, 1, new RitualAdvisorConfig(ReserveTribute: 1200));
        Check(zeroWithReserve.Warning is { } zeroWarn &&
              zeroWarn.Contains("preferred reserve", StringComparison.OrdinalIgnoreCase),
            "Configured reserve preference reports when planned remaining is below it");
        var low = Plan(
            [new RitualRewardOffer(0, "Costly", 10, 500, 50)],
            100, 500, 1, new RitualAdvisorConfig(ReserveTribute: 1200));
        Check(Decision(low, 0).Action == RitualRewardAction.Defer && Near(low.TributeAfterActions, 50) &&
              low.Warning != null,
            "Low tribute can still defer when the defer cost fits, with a below-preference warning");

        // Unknown price/cost, low-confidence and stale quotes are CHECK: never Pass or a confident spend.
        var unknownCost = Plan(
            [new RitualRewardOffer(0, "Mystery", 10, null, 50)], 2000, 500, 2);
        Check(Decision(unknownCost, 0).Action == RitualRewardAction.Check &&
              Decision(unknownCost, 0).Reason.Contains("Tribute cost", StringComparison.OrdinalIgnoreCase) &&
              Near(unknownCost.TributeAfterActions, 2000) && unknownCost.Banner == "Check" &&
              !unknownCost.RecommendReroll,
            "Missing tribute cost is CHECK without assuming a cost or spending");
        var unknownValue = Plan(
            [new RitualRewardOffer(0, "Mystery", null, 500, 50)], 2000, 500, 2);
        Check(Decision(unknownValue, 0).Action == RitualRewardAction.Check &&
              Decision(unknownValue, 0).Reason.Contains("Market value", StringComparison.OrdinalIgnoreCase) &&
              unknownValue.Banner == "Check" && !unknownValue.RecommendReroll,
            "Unknown market value is CHECK without assuming a price");
        var bothUnknown = Plan(
            [new RitualRewardOffer(0, "Mystery", null, null, null)], 2000, 500, 2);
        Check(Decision(bothUnknown, 0).Action == RitualRewardAction.Check &&
              Decision(bothUnknown, 0).Reason.Contains("unknown", StringComparison.OrdinalIgnoreCase),
            "Missing cost and value together are CHECK");
        var lowConfidence = Plan(
            [new RitualRewardOffer(0, "Thin Quote", 10, 500, LowConfidence: true)], 2000, 500, 2);
        Check(Decision(lowConfidence, 0).Action == RitualRewardAction.Check &&
              Decision(lowConfidence, 0).Reason.Contains("Low-confidence", StringComparison.OrdinalIgnoreCase) &&
              lowConfidence.Banner == "Check" && lowConfidence.Reason.Contains("Low-confidence", StringComparison.OrdinalIgnoreCase) &&
              Near(lowConfidence.TributeAfterActions, 2000) && !lowConfidence.RecommendReroll,
            "Low-confidence quote is CHECK and holds reroll advice");
        var staleQuote = Plan(
            [new RitualRewardOffer(0, "Old Quote", 10, 500, StaleQuote: true)], 2000, 500, 2);
        Check(Decision(staleQuote, 0).Action == RitualRewardAction.Check &&
              Decision(staleQuote, 0).Reason.Contains("Stale", StringComparison.OrdinalIgnoreCase) &&
              staleQuote.Banner == "Check" && staleQuote.Reason.Contains("Stale", StringComparison.OrdinalIgnoreCase) &&
              Near(staleQuote.TributeAfterActions, 2000) && !staleQuote.RecommendReroll,
            "Stale market quote is CHECK and holds reroll advice");
        var unknownBalance = Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 500)], null, 500, 2);
        Check(unknownBalance.TributeBefore is null && unknownBalance.TributeAfterActions is null &&
              unknownBalance.TributeAfterReroll is null && unknownBalance.Banner == "Check" &&
              unknownBalance.Reason.Contains("Tribute balance unknown", StringComparison.OrdinalIgnoreCase) &&
              Decision(unknownBalance, 0).Action == RitualRewardAction.Check &&
              Decision(unknownBalance, 0).Reason.Contains("Tribute balance unknown", StringComparison.OrdinalIgnoreCase),
            "Unknown tribute balance holds every reward at CHECK with no spend or reroll");

        // Missing defer fee on a valuable blocked reward is CHECK with the exact hint, never a guessed fee.
        var pendingFee = Plan(
            [
                new RitualRewardOffer(0, "Valuable Blocked", 20, 4000, null),
                new RitualRewardOffer(1, "Low", 0.1, 100),
            ],
            1500, 500, 2);
        Check(Decision(pendingFee, 0).Action == RitualRewardAction.Check &&
              Decision(pendingFee, 0).Reason.Contains("Open Defer to check fees", StringComparison.Ordinal) &&
              !pendingFee.RecommendReroll && pendingFee.Banner == "Check" &&
              pendingFee.Reason.Contains("Open Defer to check fees", StringComparison.Ordinal) &&
              Decision(pendingFee, 1).Action == RitualRewardAction.Pass &&
              Near(pendingFee.TributeAfterActions, 1500),
            "Unknown defer fee on a valuable blocked reward is CHECK with the Open Defer hint");
        var knownFee = Plan(
            [
                new RitualRewardOffer(0, "Valuable Blocked", 20, 4000, 100),
                new RitualRewardOffer(1, "Low", 0.1, 100),
            ],
            1500, 500, 2);
        Check(Decision(knownFee, 0).Action == RitualRewardAction.Defer &&
              Near(knownFee.TributeAfterActions, 1400) && knownFee.Banner == "Reroll" &&
              !knownFee.Reason.Contains("Open Defer", StringComparison.OrdinalIgnoreCase),
            "Known defer fee defers the valuable reward and releases page advice");
        var notValuableMissingFee = Plan(
            [new RitualRewardOffer(0, "Cheap Blocked", 1, 4000, null)], 1500, 500, 1);
        Check(Decision(notValuableMissingFee, 0).Action == RitualRewardAction.Pass &&
              !Decision(notValuableMissingFee, 0).Reason.Contains("Open Defer", StringComparison.OrdinalIgnoreCase),
            "Non-valuable blocked reward does not ask for a defer fee");

        // Unknown rerolls never enable reroll; zero rerolls does not prove deferral impossible.
        var unknownRerolls = Plan(
            [new RitualRewardOffer(0, "Low Ratio", 1, 1000)], 5000, 500, null);
        Check(!unknownRerolls.RecommendReroll && unknownRerolls.Banner == "Check" &&
              unknownRerolls.Reason.Contains("Rerolls remaining unknown", StringComparison.OrdinalIgnoreCase) &&
              unknownRerolls.TributeAfterReroll is null,
            "Unknown rerolls remaining never enables a reroll recommendation");
        var zeroRerollsLowPage = Plan(
            [new RitualRewardOffer(0, "Low Ratio", 1, 1000)], 5000, 500, 0);
        Check(!zeroRerollsLowPage.RecommendReroll && zeroRerollsLowPage.Banner == "Keep" &&
              zeroRerollsLowPage.Reason.Contains("no rerolls remaining", StringComparison.OrdinalIgnoreCase) &&
              zeroRerollsLowPage.TributeAfterReroll is null,
            "Zero rerolls declines reroll with a Keep recommendation");
        var zeroRerollsDefer = Plan(
            [new RitualRewardOffer(0, "Valuable", 20, 3000, 900)],
            2000, 500, 0, new RitualAdvisorConfig(ReserveTribute: 1200));
        Check(Decision(zeroRerollsDefer, 0).Action == RitualRewardAction.Defer &&
              zeroRerollsDefer.ReserveTribute == 0 && Near(zeroRerollsDefer.TributeAfterActions, 1100) &&
              zeroRerollsDefer.Warning == null && !zeroRerollsDefer.RecommendReroll,
            "Zero rerolls still permits deferral and releases the reserve");

        // Configurable thresholds.
        var custom = Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1500)],
            2000, 500, 1,
            new RitualAdvisorConfig(ReserveTribute: 0, MinValuePerTributeEx: 0.02, ValuableMinEx: 5));
        Check(Decision(custom, 0).Action == RitualRewardAction.Pass &&
              Decision(custom, 0).Reason.Contains("Below minimum", StringComparison.OrdinalIgnoreCase),
            "Configured value-per-tribute threshold rejects lower-ratio rewards");
        var highValuable = Plan(
            [new RitualRewardOffer(0, "Cheap Blocked", 20, 4000, null)],
            2000, 500, 1,
            new RitualAdvisorConfig(ReserveTribute: 0, ValuableMinEx: 100));
        Check(Decision(highValuable, 0).Action == RitualRewardAction.Pass,
            "Configured valuable-minimum limits CHECK fee hints to valuable blocked rewards");

        // Mixed unknown items, slot order and per-tile decision mapping (unpriced/filtered items must not shift).
        var mixedRewards = new List<Poe2Live.RitualReward>
        {
            Reward("Unknown Price", "art0", cost: 500, defer: 50, x: 100, y: 100),
            Reward("Good Take", "art1", cost: 500, defer: 50, x: 200, y: 100),
            Reward("Low Confidence", "art2", cost: 500, defer: 50, x: 100, y: 200),
            Reward("Valuable Defer", "art3", cost: 3000, defer: 100, x: 200, y: 200),
        };
        var skipped = PlanShop([
            new(0, "Cheap unique", "Unique", false, 1, 99.99, 99.99, false, 1, 1),
            new(1, "Cheap rare", "Rare", true, 1, 29.99, 29.99, false, 5000, null),
            new(2, "Missing cost", "Normal", true, 1, 10, 10, false, null, null)
        ], 1017, 1000, 1, staleQuotes: false);
        Check(skipped.Rewards.All(r => r.Action == RitualRewardAction.Pass) &&
              skipped.TotalTakenValueEx == 0 && skipped.TributeAfterActions == 1017 &&
              skipped.RecommendReroll && skipped.TributeAfterReroll == 17,
            "Below-floor rewards spend nothing and cannot block rerolls");
        var threshold = PlanShop([
            new(0, "Unique", "Unique", true, 1, 100, 100, false, 100, null),
            new(1, "Stack", "Normal", true, 2, 15, 30, false, 100, null)
        ], 200, 1000, 1, staleQuotes: false);
        Check(threshold.Rewards.All(r => r.Action == RitualRewardAction.Take) &&
              threshold.TotalTakenValueEx == 130, "Both inclusive thresholds use stack totals");
        var mixedShop = new List<RitualShopReward>
        {
            new(0, "Unknown Price", "Normal", true, 1, null, null, false, 500, 50),
            new(1, "Good Take", "Normal", true, 2, 20, 40, false, 500, 50),
            new(2, "Low Confidence", "Normal", true, 1, 40, 40, true, 500, 50),
            new(3, "Valuable Defer", "Normal", true, 1, 40, 40, false, 3000, 100),
        };
        var mixedPlan = PlanShop(mixedShop, 2000, 500, 2, staleQuotes: false);
        Check(mixedPlan.Rewards.Count == 4 &&
              Decision(mixedPlan, 0).Action == RitualRewardAction.Check &&
              Decision(mixedPlan, 1).Action == RitualRewardAction.Take &&
              Decision(mixedPlan, 2).Action == RitualRewardAction.Check &&
              Decision(mixedPlan, 3).Action == RitualRewardAction.Defer &&
              Near(mixedPlan.TributeAfterActions, 1400),
            "Mixed unpriced/known/low-confidence rewards keep one shared budget and explicit CHECK actions");
        var mixedLabels = RitualOverlayLayout.BuildDecisionLabels(mixedPlan, mixedRewards);
        Check(mixedLabels.Count == 4 && mixedLabels.All(l => l.Slot >= 0 && l.Slot < mixedRewards.Count) &&
              mixedLabels.All(l => l.X == mixedRewards[l.Slot].X && l.Y == mixedRewards[l.Slot].Y &&
                                   l.W == mixedRewards[l.Slot].W && l.H == mixedRewards[l.Slot].H),
            "Decision labels stay anchored to the exact reward tile for their slot");
        Check(mixedLabels[0].Text == "CHECK" && mixedLabels[1].Text == "TAKE" &&
              mixedLabels[2].Text == "CHECK" && mixedLabels[3].Text == "DEFER" &&
              mixedLabels[0].Color == RitualOverlayLayout.DecisionColor(RitualRewardAction.Check) &&
              mixedLabels[1].Color == RitualOverlayLayout.DecisionColor(RitualRewardAction.Take) &&
              mixedLabels[3].Color == RitualOverlayLayout.DecisionColor(RitualRewardAction.Defer),
            "Decision labels carry concise TAKE/DEFER/PASS/CHECK text and distinct colors");
        var shuffledOffers = new[]
        {
            new RitualRewardOffer(3, "Valuable Defer", 20, 3000, 100),
            new RitualRewardOffer(1, "Good Take", 10, 500, 50),
            new RitualRewardOffer(0, "Unknown Price", null, 500, 50),
        };
        var shuffledPlan = Plan(shuffledOffers, 2000, 500, 2);
        var shuffledLabels = RitualOverlayLayout.BuildDecisionLabels(shuffledPlan, mixedRewards);
        Check(shuffledLabels.Count == 3 &&
              shuffledLabels.Single(l => l.Slot == 0).X == mixedRewards[0].X &&
              shuffledLabels.Single(l => l.Slot == 1).X == mixedRewards[1].X &&
              shuffledLabels.Single(l => l.Slot == 3).Y == mixedRewards[3].Y &&
              shuffledLabels.Single(l => l.Slot == 0).Text == "CHECK" &&
              shuffledLabels.Single(l => l.Slot == 1).Text == "TAKE" &&
              shuffledLabels.Single(l => l.Slot == 3).Text == "DEFER",
            "Out-of-order offers map verdicts by slot, not list position");

        // Summary formatting, layout and screen fit (no overlap with reward tiles).
        var summaryPlan = Plan(
            [new RitualRewardOffer(0, "Good Reward", 10, 1000)], 3501, 1000, 2);
        var roll = Plan([new RitualRewardOffer(0, "Low Ratio", 1, 1000)], 1017, 1000, 1);
        var rollLabel = RitualOverlayLayout.BuildSummary(roll, [], 1920, 1080);
        Check(roll.RecommendReroll && rollLabel.Line1.Contains("Tribute 1017 -> 17 ") &&
              rollLabel.Line1.Contains("cost 1000"), "Summary deducts the live reroll fee once");
        Check(RitualOverlayLayout.BuildSummary(knownFee, [], 1920, 1080).Line1.Contains("1500 -> 900 "),
            "Summary deducts both defer and reroll fees");
        var review = Plan([new RitualRewardOffer(0, "Unknown", null, 1000)], 1017, 1000, 1);
        var reviewLabel = RitualOverlayLayout.BuildSummary(review, [], 1920, 1080);
        Check(reviewLabel.Line1.Contains("If rerolled: 17") && reviewLabel.Line2.Contains("CHECK"),
            "Conditional preview does not recommend rerolling unknown offers");
        Check(!RitualOverlayLayout.BuildSummary(zeroRerollsLowPage, [], 1920, 1080).Line1.Contains("If rerolled"),
            "No preview for exhausted rerolls");
        var summary = RitualOverlayLayout.BuildSummary(summaryPlan, mixedRewards, 1920, 1080);
        Check(summary.Line1.Contains("Tribute 3501 -> 1501", StringComparison.Ordinal) &&
              summary.Line1.Contains("Rerolls 2", StringComparison.Ordinal) &&
              summary.Line2.Contains("MARKED ITEMS, THEN REROLL", StringComparison.Ordinal),
            "Summary shows known tribute, planned remaining, rerolls and recommendation");
        Check(RitualOverlayLayout.FitsScreen(summary.X, summary.Y, summary.W, summary.H, 1920, 1080) &&
              mixedRewards.All(r => !RitualOverlayLayout.Intersects(summary.X, summary.Y, summary.W, summary.H, r.X, r.Y, r.W, r.H)),
            "Summary panel fits the screen and avoids covering reward tiles");
        var unknownPlan = PlanShop(mixedShop, null, 500, 2, staleQuotes: false);
        var unknownSummary = RitualOverlayLayout.BuildSummary(unknownPlan, mixedRewards, 1920, 1080);
        Check(unknownSummary.Line1.Contains("Tribute ? -> ?", StringComparison.Ordinal) &&
              unknownSummary.Line2.Contains("CHECK", StringComparison.Ordinal) &&
              RitualOverlayLayout.FitsScreen(unknownSummary.X, unknownSummary.Y, unknownSummary.W, unknownSummary.H, 1920, 1080) &&
              mixedRewards.All(r => !RitualOverlayLayout.Intersects(unknownSummary.X, unknownSummary.Y, unknownSummary.W,
                  unknownSummary.H, r.X, r.Y, r.W, r.H)),
            "Unknown tribute summary shows CHECK, fits and avoids rewards");
        var topRewards = new List<Poe2Live.RitualReward>
        {
            Reward("Top", "t", x: 20, y: 10),
            Reward("Top2", "t2", x: 90, y: 10),
        };
        var topSummary = RitualOverlayLayout.BuildSummary(summaryPlan, topRewards, 1280, 720);
        Check(RitualOverlayLayout.FitsScreen(topSummary.X, topSummary.Y, topSummary.W, topSummary.H, 1280, 720) &&
              topRewards.All(r => !RitualOverlayLayout.Intersects(topSummary.X, topSummary.Y, topSummary.W,
                  topSummary.H, r.X, r.Y, r.W, r.H)) && topSummary.Y > 60,
            "Summary placement falls back outside the grid when the panel has no room above it");
        var tiny = RitualOverlayLayout.PlaceSummary(new (float X, float Y, float W, float H)[] { (10f, 10f, 300f, 180f) },
            320, 200, 500, 60);
        Check(tiny.W == 0 && tiny.H == 0,
            "Hide summary when every placement overlaps a reward");
        var pendingSummary = RitualOverlayLayout.BuildSummary(pendingFee, mixedRewards, 1920, 1080);
        Check(pendingSummary.Line2.Contains(RitualAdvisor.CheckFeesHint, StringComparison.Ordinal),
            "Summary explains how to reveal missing defer fees");

        // Headhunter and Mageblood get the budget before better ratios, floors, quote quality and the reserve.
        RitualShopReward other = new(1, "Good Take", "Normal", true, 1, 500, 500, false, 1000, 50);
        RitualPagePlan Chase(string name, double? value, int? cost, int? fee, int balance) => RitualAdvisor.PlanShop(
            [new(0, name, "Unique", false, 1, value, value, true, cost, fee), other], balance, 500, 2, staleQuotes: true,
            new RitualAdvisorConfig(ReserveTribute: 2000));
        foreach (var name in new[] { "Headhunter", "Mageblood" })
        {
            var buyBelt = Chase(name, null, 1900, null, 2000);
            Check(Decision(buyBelt, 0).Action == RitualRewardAction.Take && Near(buyBelt.TributeAfterActions, 100),
                "Affordable chase belt is taken without a price and despite the reserve");
        }
        var deferBelt = Chase("Headhunter", 100000, 9000, 950, 1000);
        Check(Decision(deferBelt, 0).Action == RitualRewardAction.Defer && Near(deferBelt.TributeAfterActions, 50) &&
              Decision(deferBelt, 1).Action != RitualRewardAction.Take,
            "Chase belt defer fee is paid before other rewards");
        foreach (var openBelt in new[] { Chase("Mageblood", 100000, 9000, null, 5000), Chase("Mageblood", 100000, 9000, 5001, 5000) })
        {
            var label = RitualOverlayLayout.BuildSummary(openBelt, mixedRewards, 1920, 1080);
            Check(Decision(openBelt, 0).Action == RitualRewardAction.Check && !openBelt.RecommendReroll &&
                  Decision(openBelt, 1).Action == RitualRewardAction.Pass && Near(openBelt.TributeAfterActions, 5000) &&
                  label.Line2.StartsWith("MAGEBLOOD: CHECK", StringComparison.Ordinal),
                "Unresolved chase belt holds all tribute and blocks rerolls");
        }
        Check(!RitualAdvisor.PlanShop([new(0, "Headhunter", "Normal", true, 1, 1, 1, false, 10, 1)], 100, 500, 0, false)
                .Rewards[0].Chase, "Only uniques count as chase belts");
        Check(RitualOverlayLayout.BuildDecisionLabels(skipped, mixedRewards).Count == 0, "Ignored rewards are not marked");

        // The reroll button sits above the grid and must stay visible.
        (float X, float Y, float W, float H)[] rerollButton = [(120f, 50f, 120f, 44f)];
        var raised = RitualOverlayLayout.BuildSummary(summaryPlan, mixedRewards, 1920, 1080, rerollButton);
        Check(raised.H > 0 && !RitualOverlayLayout.Intersects(raised.X, raised.Y, raised.W, raised.H, 120, 50, 120, 44) &&
              RitualOverlayLayout.Intersects(summary.X, summary.Y, summary.W, summary.H, 120, 50, 120, 44),
            "Summary moves off the reroll button");

        // Page invalidation fingerprint (area + ordered grid + balance/reroll state).
        var tribute = new RitualTribute(3501, 1000, 2);
        var pageKey = RitualAdvisor.BuildPageKey(7, [Reward("A", "a"), Reward("B", "b")], tribute);
        Check(pageKey == RitualAdvisor.BuildPageKey(7, [Reward("A", "a"), Reward("B", "b")], tribute) &&
              pageKey != RitualAdvisor.BuildPageKey(8, [Reward("A", "a"), Reward("B", "b")], tribute) &&
              pageKey != RitualAdvisor.BuildPageKey(7, [Reward("B", "b"), Reward("A", "a")], tribute) &&
              pageKey != RitualAdvisor.BuildPageKey(7, [Reward("A", "a", cost: 200), Reward("B", "b")], tribute) &&
              pageKey != RitualAdvisor.BuildPageKey(7, [Reward("A", "a"), Reward("B", "b")], tribute with { Balance = 3500 }) &&
              pageKey != RitualAdvisor.BuildPageKey(7, [Reward("A", "a"), Reward("B", "b")], tribute with { RerollsRemaining = 1 }),
            "Ritual page fingerprint changes on page, area, reward order/cost, balance or reroll changes");

        Check(RitualOverlayPolicy.ScanIntervalMs(true) < RitualOverlayPolicy.StaleMs,
            "Open rewards refresh before labels expire even with the advisor disabled");
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        Check(RitualOverlayPolicy.IsFresh(true, true, 7, 7, now, now.AddMilliseconds(500)) &&
              RitualOverlayPolicy.IsFresh(true, true, 7, 7, now, now.AddMilliseconds(RitualOverlayPolicy.StaleMs)),
            "Fresh ritual snapshot stays visible up to the stale threshold");
        Check(!RitualOverlayPolicy.IsFresh(false, true, 7, 7, now, now) &&
              !RitualOverlayPolicy.IsFresh(true, false, 7, 7, now, now) &&
              !RitualOverlayPolicy.IsFresh(true, true, 7, 8, now, now) &&
              !RitualOverlayPolicy.IsFresh(true, true, 7, 7, default, now) &&
              !RitualOverlayPolicy.IsFresh(true, true, 7, 7, now, now.AddMilliseconds(RitualOverlayPolicy.StaleMs + 1)) &&
              !RitualOverlayPolicy.IsFresh(true, true, 7, 7, now, now.AddMilliseconds(-1)),
            "Snapshot hides on close, not-in-game, area change, missing capture or stale time");
        Check(RitualOverlayPolicy.ShowPriceChips(true, true) &&
              !RitualOverlayPolicy.ShowPriceChips(false, true) &&
              !RitualOverlayPolicy.ShowPriceChips(true, false) &&
              RitualOverlayPolicy.ShowAdvice(true, true) &&
              !RitualOverlayPolicy.ShowAdvice(false, true) &&
              !RitualOverlayPolicy.ShowAdvice(true, false),
            "Price chips and advisor advice are independently toggleable and both require a fresh snapshot");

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
