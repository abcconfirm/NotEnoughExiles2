using System.Numerics;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Core.Game;

/// <summary>Grand Expedition route preferences. Scores are relative weights, never currency estimates.</summary>
public static class GrandExpedition
{
    // Bit positions are the stable indices of the embedded Expedition2Runes catalog.
    private const int OpulentIndex = 20;
    private const ulong Opulent = 1UL << OpulentIndex;
    private const ulong TierS = (1UL << 32) | (1UL << 29) | (1UL << 26); // Power, Death, Bond
    private const ulong Rebirth = 1UL << 15;
    private const ulong TierA = (1UL << 31) | (1UL << 30) | Rebirth; // Time, Oath, Rebirth
    private const ulong TierB = (1UL << 23) | (1UL << 24) | (1UL << 25) | (1UL << 27) | (1UL << 28);
    private const ulong Good = Opulent | TierS | TierA;

    public enum RouteGoal { Current, BestRunes, MostMoney, FewestRunes }

    public readonly record struct Scoring(RouteGoal Goal, float[]? Multipliers)
    {
        public double PriceWeight(double configured) => Goal == RouteGoal.MostMoney ? 10 : configured;

        public double Quality(ulong mask)
        {
            if (Multipliers == null) return BaseQuality(mask);
            double sum = 0;
            while (mask != 0)
            {
                var i = BitOperations.TrailingZeroCount(mask);
                sum += BaseQuality(1UL << i) * Multiplier(i);
                mask &= mask - 1;
            }
            return sum;
        }

        public double Multiplier(int i) => Multipliers != null && i < Multipliers.Length ? Multipliers[i] : 1;
    }

    public readonly record struct Choice(RuneMonolithCatalog.Offer Recipe, double Ex, bool Protected);
    public sealed record Site(int Holes, bool Locked, bool SlotsKnown, Choice[] Choices);
    public readonly record struct Pick(Choice Choice, ulong Added, double Score);

    public static Choice Price(RuneMonolithCatalog.Offer recipe, double totalEx, double exPerDivine)
    {
        if (!double.IsFinite(totalEx) || totalEx < 0) totalEx = 0;
        var keep = recipe.Name == "Divine Orb" || (exPerDivine > 1 && totalEx >= exPerDivine);
        return new(recipe, totalEx, keep);
    }

    public static bool Changed(Poe2Expedition.Snapshot previous, Poe2Expedition.Snapshot current)
    {
        // Expedition markers accumulate as the player explores the area.
        if (current.Targets.Count(t => t.Kind == Poe2Expedition.TargetKind.ChestCurrencyRare) !=
            previous.Targets.Count(t => t.Kind == Poe2Expedition.TargetKind.ChestCurrencyRare)) return true;
        if (!current.IsLogbook) return false;
        using var prior = previous.Targets.Where(t => t.Site != null).GetEnumerator();
        foreach (var t in current.Targets)
        {
            if (t.Site is not { } site) continue;
            if (!prior.MoveNext() || prior.Current.Grid != t.Grid || prior.Current.Site is not { } old ||
                old.Locked != site.Locked || old.Holes != site.Holes || old.SlotsKnown != site.SlotsKnown ||
                !old.Choices.AsSpan().SequenceEqual(site.Choices)) return true;
        }
        return prior.MoveNext();
    }

    private static double BaseQuality(ulong mask) =>
        ((mask & Opulent) != 0 ? 120 : 0) + 45 * BitOperations.PopCount(mask & TierS) +
        24 * BitOperations.PopCount(mask & TierA) + 5 * BitOperations.PopCount(mask & TierB) +
        BitOperations.PopCount(mask & ~(Good | TierB));

    // One attainable recipe per station. Only its highlighted slots carry forward.
    public static Pick Choose(Site site, ulong carried, double progress, double priceWeight, ulong sameBlast = 0, Scoring scoring = default)
    {
        Pick best = default;
        foreach (var choice in site.Choices)
        {
            if (best.Choice.Protected && !choice.Protected) continue;
            var recipe = choice.Recipe;
            var added = site.SlotsKnown ? recipe.SpreadMask & ~(carried | sameBlast) : 0;
            var local = recipe.RuneMask & ~(carried | sameBlast | added);
            var large = recipe.Size >= 7;
            var score = 4 + choice.Ex * scoring.PriceWeight(priceWeight) + (choice.Protected ? 250 : 0);
            if (scoring.Goal == RouteGoal.FewestRunes)
                score += 500 * (2 - progress) / Math.Max(1, recipe.Size) + scoring.Quality(added) * 0.01;
            else if (scoring.Goal != RouteGoal.MostMoney)
            {
                score += scoring.Quality(added) * (2.0 - 1.8 * progress) * (scoring.Goal == RouteGoal.BestRunes ? 4 : 1);
                score += scoring.Quality(local) * (large ? 0.18 : 0.04);
                // Large waves benefit from previously spread runes. Extra travel alone earns nothing.
                if (large)
                {
                    score += (recipe.Size - 6) * 15 + scoring.Quality(carried & ~recipe.RuneMask) * 0.5;
                    if (recipe.Size >= 8 && (local & Opulent) != 0) score += 25 * scoring.Multiplier(OpulentIndex);
                }
            }
            if ((choice.Protected && !best.Choice.Protected) || score > best.Score)
                best = new(choice, added, score);
        }
        return best;
    }

    public static string RuneNames(ulong mask) => string.Join("/", Enumerable.Range(0, Poe2.RuneStation.RuneCount)
        .Where(i => (mask & (1UL << i)) != 0).Select(RuneMonolithCatalog.Instance.RuneName));

    public readonly record struct RuneContext(ulong Carried, ulong SameBlast, double Progress, bool HighFloor);

    // A null row identifies a recipe by rune sequence only when multiple rows share a reward.
    public static (int? Row, string Text, bool Take)? PanelAdvice(
        IReadOnlyList<Poe2Runeforge.RuneReward> rows, IReadOnlyList<Poe2Expedition.MonolithInput> stations,
        NumVec2 player, ExpeditionPlanner.PlanResult? plan, double priceWeight, Scoring scoring = default)
    {
        if (rows.Count == 0 || stations.Count == 0) return null;
        // The panel exposes rewards, not a station ID. Require proximity and a matching offer.
        var station = stations.MinBy(m => NumVec2.DistanceSquared(m.Grid, player));
        if (station.Collected || station.Site is not { Choices.Length: > 0 } site ||
            NumVec2.DistanceSquared(station.Grid, player) > 30 * 30) return null;

        if (scoring.Goal == RouteGoal.MostMoney && !stations.Any(s => s.BestEx > 0 || s.Site?.Choices.Any(c => c.Ex > 0) == true))
            scoring = scoring with { Goal = RouteGoal.Current };
        var context = plan?.RuneContexts?.GetValueOrDefault(station.Grid) ?? default;
        var pick = Choose(site, context.Carried, context.Progress, Math.Clamp(priceWeight, 0, 10), context.SameBlast, scoring);
        var recipe = pick.Choice.Recipe;
        var row = -1;
        var ambiguous = false;
        for (var i = 0; i < rows.Count; i++)
        {
            if (!Poe2Runeforge.Matches(rows[i], recipe)) continue;
            if (row >= 0) ambiguous = true;
            row = i;
        }
        if (row < 0) return null;
        ambiguous |= site.Choices.Any(c => c.Recipe != recipe && Poe2Runeforge.Matches(rows[row], c.Recipe));

        var (action, spread) = Verdict(site, pick, context.Progress, context.HighFloor, scoring);
        var take = action is "Keep" or "Keep 1 div+";
        if (pick.Added == 0 && site.SlotsKnown && recipe.SpreadMask != 0)
            spread = $"{RuneNames(recipe.SpreadMask)} ({spread})";
        var text = $"{(take ? "Take" : action)} | {spread}";
        return ambiguous ? (null, $"{text}  |  {recipe.Runes}", take) : (row, text, take);
    }

    public static string Describe(Site site, Pick pick, double progress, bool highFloor, Scoring scoring = default)
    {
        var (action, spread) = Verdict(site, pick, progress, highFloor, scoring);
        var choice = pick.Choice;
        var r = choice.Recipe;
        var reward = r.Name.Length > 0 ? r.Name : r.Description;
        var value = choice.Ex > 0 ? $" ({choice.Ex:0.#} ex)" : " (unpriced)";
        return $"{action} {r.Size}r | {spread} | {r.Count}x {reward}{value}";
    }

    private static (string Action, string Spread) Verdict(Site site, Pick pick, double progress, bool highFloor, Scoring scoring)
    {
        var choice = pick.Choice;
        var r = choice.Recipe;
        var spread = !site.SlotsKnown ? "slots unknown" : pick.Added != 0
            ? RuneNames(pick.Added)
            : r.SpreadMask == 0 ? "no spread" : "duplicate";
        var finisher = r.Size >= 8 && (r.RuneMask & Opulent) != 0 && (r.SpreadMask & Opulent) == 0;
        if (finisher)
            spread += " + local Opulent";
        var late = progress >= 0.65;
        var weak = (pick.Added & Good) == 0 ||
            (progress < 0.4 && site.Holes == 5 && (pick.Added & (Good & ~Rebirth)) == 0);
        var reroll = scoring.Goal is not (RouteGoal.MostMoney or RouteGoal.FewestRunes) &&
            !site.Locked && !choice.Protected && site.SlotsKnown && weak &&
            !finisher && !(late && r.Size >= 7) && (site.Holes <= 5 || highFloor);
        var action = site.Locked ? "Selected" : choice.Protected ? "Keep 1 div+" :
            !site.SlotsKnown || (scoring.Goal == RouteGoal.MostMoney && choice.Ex <= 0) ? "Check" :
            reroll ? (choice.Ex > 0 ? "Reroll" : "Check value before reroll") : "Keep";
        return (action, spread);
    }
}
