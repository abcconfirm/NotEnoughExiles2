using NumVec2 = System.Numerics.Vector2;

namespace POE2Radar.Overlay.Navigation;

/// <summary>
/// Draw-only visit-order planner for Ritual Grind: shortest open tour from the player through the
/// remaining ritual altars and map bosses (nearest-neighbour + 2-opt). Pure geometry; sends nothing.
/// shortcut: orders by straight-line grid distance, not walk-time; upgrade if terrain detours need weighting.
/// </summary>
public static class RitualGrindPlanner
{
    public static List<string> Order(NumVec2 start, IReadOnlyList<NavTarget> targets)
    {
        var items = new List<NavTarget>(targets.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in targets)
            if (AutoRadarMatcher.IsRitualGrindTarget(target) && seen.Add(target.Id)) items.Add(target);
        if (items.Count <= 1) return items.ConvertAll(t => t.Id);

        // Greedy nearest-neighbour seed from the player's current grid.
        var remaining = new List<int>(items.Count);
        for (var i = 0; i < items.Count; i++) remaining.Add(i);
        var order = new List<int>(items.Count);
        var cursor = start;
        while (remaining.Count > 0)
        {
            var best = 0;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < remaining.Count; i++)
            {
                var candidate = items[remaining[i]];
                var distance = NumVec2.DistanceSquared(cursor, candidate.Grid);
                if (distance < bestDistance - 0.0001f ||
                    (Math.Abs(distance - bestDistance) <= 0.0001f &&
                     string.CompareOrdinal(candidate.Id, items[remaining[best]].Id) < 0))
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            var chosen = remaining[best];
            remaining.RemoveAt(best);
            order.Add(chosen);
            cursor = items[chosen].Grid;
        }

        // 2-opt on the open path (start fixed): apply the best segment reversal each pass.
        var length = Length(start, order, items);
        var trial = new List<int>(order.Count);
        for (var pass = 0; pass < 16; pass++)
        {
            var bestDelta = 0f;
            int bestI = -1, bestJ = -1;
            for (var i = 0; i < order.Count - 1; i++)
                for (var j = i + 1; j < order.Count; j++)
                {
                    trial.Clear(); trial.AddRange(order);
                    trial.Reverse(i, j - i + 1);
                    var delta = Length(start, trial, items) - length;
                    if (delta < bestDelta - 0.0001f) { bestDelta = delta; bestI = i; bestJ = j; }
                }
            if (bestI < 0) break;
            order.Reverse(bestI, bestJ - bestI + 1);
            length += bestDelta;
        }

        var result = new List<string>(order.Count);
        foreach (var index in order) result.Add(items[index].Id);
        return result;
    }

    private static float Length(NumVec2 start, List<int> order, List<NavTarget> items)
    {
        var total = 0f;
        var previous = start;
        foreach (var index in order)
        {
            total += NumVec2.Distance(previous, items[index].Grid);
            previous = items[index].Grid;
        }
        return total;
    }
}
