using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Core.Pathfinding;
using Cell = (int x, int y);
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>Ritual selection and terrain-aware routing. One instance per planning worker.</summary>
public sealed class RitualGrindPlanner
{
    public sealed record Tour(string[] Order, IReadOnlyList<Cell> First, List<Cell> Rest);
    private Poe2Live.TerrainData? _terrain;
    private readonly Dictionary<(Cell, Cell), IReadOnlyList<Cell>> _legs = new();

    /// <summary>Boss first, then altars. A boss-room marker the player already reached goes last, so a kill the
    /// radar could not confirm never holds the route there.</summary>
    private static int Rank(NavTarget target) => AutoRadarMatcher.IsRitualAltar(target) ? 1 : target.Visited ? 2 : 0;

    public Tour Plan(PathPlanner planner, Poe2Live.TerrainData terrain, Cell start, NavTarget[] stops)
    {
        if (!ReferenceEquals(_terrain, terrain) || _legs.Count > 128) _legs.Clear();
        _terrain = terrain;
        int n = stops.Length;
        var cells = stops.Select(t => ((int)t.Grid.X, (int)t.Grid.Y)).Append(start).ToArray();
        var paths = new IReadOnlyList<Cell>[n + 1, n + 1];
        var costs = new double[n + 1, n + 1];
        for (int i = n; i > 0; i--)
            for (int j = 0; j < i; j++)
            {
                var key = (cells[i], cells[j]);
                if (!_legs.TryGetValue(key, out var path))
                    _legs[key] = path = planner.Plan(terrain, cells[i], cells[j]);
                paths[i, j] = path;
                double length = path.Count == 0 ? double.PositiveInfinity : 0;
                for (int k = 1; k < path.Count; k++)
                    length += double.Hypot(path[k].x - path[k-1].x, path[k].y - path[k-1].y);
                costs[i, j] = costs[j, i] = length;
            }

        // At most eight selected stops. Maximize reachable stops, keep the rank order, then minimize distance.
        var ranks = stops.Select(Rank).ToArray();
        var trial = new int[n];
        int[] best = [];
        double shortest = 0;
        void Visit(int from, int mask, int depth, double length)
        {
            if (best.Length == n && length >= shortest) return;
            if (depth > best.Length || (depth == best.Length && length < shortest))
            {
                best = trial[..depth];
                shortest = length;
            }
            for (int j = 0; j < n; j++)
            {
                if ((mask & (1 << j)) != 0 || !double.IsFinite(costs[from, j])) continue;
                var early = false;
                for (int k = 0; k < n; k++)
                    early |= (mask & (1 << k)) == 0 && ranks[k] < ranks[j] && double.IsFinite(costs[from, k]);
                if (early) continue;
                trial[depth] = j;
                Visit(j, mask | (1 << j), depth + 1, length + costs[from, j]);
            }
        }
        Visit(n, 0, 0, 0);
        var rest = new List<Cell>();
        for (int k = 1; k < best.Length; k++)
        {
            int a = best[k-1], b = best[k];
            var leg = a > b ? paths[a, b] : paths[b, a].Reverse();
            rest.AddRange(leg.Skip(1));
        }
        return new(best.Select(i => stops[i].Id).ToArray(), best.Length == 0 ? [] : paths[n, best[0]], rest);
    }

    // Provisional selection priority before the background terrain plan is available.
    public static List<string> Order(NumVec2 start, IReadOnlyList<NavTarget> targets)
    {
        var items = new List<NavTarget>(targets.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in targets)
            if (AutoRadarMatcher.IsRitualGrindTarget(target) && seen.Add(target.Id)) items.Add(target);
        var result = new List<string>(items.Count);
        foreach (var group in items.GroupBy(Rank).OrderBy(g => g.Key))
        {
            var ordered = OrderGroup(start, group.ToList());
            result.AddRange(ordered.Select(t => t.Id));
            start = ordered[^1].Grid;
        }
        return result;
    }

    private static List<NavTarget> OrderGroup(NumVec2 start, List<NavTarget> items)
    {
        if (items.Count <= 1) return items;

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

        return order.ConvertAll(index => items[index]);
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
