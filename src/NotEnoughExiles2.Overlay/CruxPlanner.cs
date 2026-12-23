using NotEnoughExiles2.Core.Game;
using Grid = (int X, int Y);
using Node = NotEnoughExiles2.Core.Game.Poe2Atlas.AtlasNodeLive;

namespace NotEnoughExiles2.Overlay;

/// <summary>Orders the unfinished Crux of Nothingness nodes so that the most of them are reached with the
/// fewest maps. Maps already on the way to one Crux count as done for the next, so close groups come first.
/// Pure math on the Atlas graph, draw-only.</summary>
public static class CruxPlanner
{
    public const string BestColor = "#FFD34D";
    public const string LaterColor = "#9FB4FF";
    public const string StartColor = "#6EE787";
    private const int DrawnStops = 3;     // later stops only get their number, not a line
    private const int Limit = 40;         // solve time bound: only the closest ones
    private const int MapCost = 1000;     // the small tie-breakers below can never add up to a map

    /// <summary>One Crux. <see cref="Maps"/> are the maps to run after the previous stop, <see cref="Total"/> all so far.
    /// Stops of one <see cref="Group"/> belong together; group 1 pays off most.</summary>
    public sealed record Stop(int Order, int Group, Grid Grid, IReadOnlyList<string> Maps, int Total, bool Draw, List<Grid> Path)
    {
        public string Label => $"{Order}. Crux - {(Maps.Count == 0 ? "ready" : Maps.Count == 1 ? "1 map" : $"{Maps.Count} maps")}";
        public string Color => Group == 1 ? BestColor : LaterColor;
        public AtlasMark Mark(in Node node) => CruxPlanner.Mark(node, Label, Color, Draw);
    }

    public sealed record Plan(IReadOnlyList<Stop> Stops, int Unreachable)
    {
        public static readonly Plan Empty = new([], 0);
        /// <summary>The map to run now, or null when the first Crux is ready.</summary>
        public Grid? Start => Stops is [{ Maps.Count: > 0 } first, ..] ? first.Path[0] : null;
    }

    /// <summary>The game only loads the part of the Atlas around the view. This keeps everything seen so far, so a
    /// Crux does not drop out of the plan when its region unloads. World thread only.</summary>
    public sealed class Memory
    {
        private readonly Dictionary<Grid, Node> _nodes = [];
        private readonly Dictionary<Grid, List<Grid>> _graph = [];

        public Node? Find(Grid grid) => _nodes.TryGetValue(grid, out var node) ? node : null;

        public Plan Solve(IReadOnlyList<Node> nodes, IReadOnlyDictionary<Grid, List<Grid>> graph)
        {
            // Another character has other maps in the same places.
            int same = 0, other = 0;
            foreach (var n in nodes)
                if (n.MapCode.Length > 0 && _nodes.TryGetValue(n.Grid, out var old)) { if (old.MapCode == n.MapCode) same++; else other++; }
            if (other > same) { _nodes.Clear(); _graph.Clear(); }

            foreach (var n in nodes) if (n.MapCode.Length > 0) _nodes[n.Grid] = n;
            foreach (var (grid, neighbours) in graph)
            {
                if (!_graph.TryGetValue(grid, out var known)) _graph[grid] = known = [];
                foreach (var next in neighbours) if (!known.Contains(next)) known.Add(next);
            }
            return CruxPlanner.Solve([.. _nodes.Values], _graph);
        }
    }

    public static Plan Solve(IReadOnlyList<Node> nodes, IReadOnlyDictionary<Grid, List<Grid>> graph)
    {
        var cost = new Dictionary<Grid, int>(nodes.Count);
        var names = new Dictionary<Grid, string>(nodes.Count);
        var open = new List<Grid>();
        var left = new HashSet<Grid>();
        foreach (var n in nodes)
        {
            if (n.Completed) continue;    // whatever a finished map unlocks is already accessible
            var crux = n.MapCode == Poe2Atlas.CruxCode;
            // Equal distance: prefer maps with content and avoid the hard boss maps.
            cost[n.Grid] = crux ? 0 : n.Kind is "Citadel" or "Castle" or "Boss" ? MapCost + 3 : n.HasContent ? MapCost - 1 : MapCost;
            names[n.Grid] = n.MapName.Length > 0 ? n.MapName : "Unknown map";
            if (n.Accessible) open.Add(n.Grid);
            if (crux) left.Add(n.Grid);
        }
        if (left.Count == 0) return Plan.Empty;

        var done = new HashSet<Grid>();   // maps the plan has already run
        var from = Search(graph, cost, open, done);
        var unreachable = left.RemoveWhere(c => !from.Cost.ContainsKey(c));
        left.IntersectWith(left.OrderBy(c => from.Cost[c]).ThenBy(c => c).Take(Limit).ToList());
        var between = left.ToDictionary(c => c, c => Search(graph, cost, [], [c]).Cost);

        var stops = new List<Stop>();
        var total = 0;
        for (var group = 1; left.Count > 0; group++)
        {
            var draw = stops.Count < DrawnStops;    // whole groups, so a connected pair stays together
            foreach (var goal in Group(left, from.Cost, between))
            {
                left.Remove(goal);
                var path = new List<Grid> { goal };
                while (from.Previous.TryGetValue(path[^1], out var previous)) path.Add(previous);
                path.Reverse();
                var maps = path.Where(g => cost[g] > 0 && !done.Contains(g)).Select(g => names[g]).ToArray();
                total += maps.Length;
                stops.Add(new Stop(stops.Count + 1, group, goal, maps, total, draw, path));
                done.UnionWith(path);
                from = Search(graph, cost, open, done);
            }
        }
        return new Plan(stops, unreachable);
    }

    public static AtlasMark StartMark(in Node node) => Mark(node, "Run next", StartColor, true);

    private static AtlasMark Mark(in Node node, string label, string color, bool arrow) => new(node.X, node.Y, true, node.HasContent,
        false, node.Unlocked, node.Biome, node.IconType, label, color, arrow ? label : null, color, true, node.Element, null, node.Visible);

    /// <summary>The next Crux nodes with the most stops per map. Tries every start and adds the closest one each time.</summary>
    private static List<Grid> Group(HashSet<Grid> left, Dictionary<Grid, int> from, Dictionary<Grid, Dictionary<Grid, int>> between)
    {
        List<Grid> best = [];
        long bestCost = 0;
        foreach (var start in left.OrderBy(c => from[c]).ThenBy(c => c))
        {
            var chain = new List<Grid>();
            var reach = left.ToDictionary(c => c, c => from[c]);
            long sum = 0;
            for (Grid? next = start; next is { } grid;)
            {
                sum += reach[grid];
                reach.Remove(grid);
                chain.Add(grid);
                // Every Crux run takes time too, so it counts as one map.
                var time = sum + (long)chain.Count * MapCost;
                if (best.Count == 0 || chain.Count * bestCost > best.Count * time) { best = [.. chain]; bestCost = time; }
                foreach (var other in reach.Keys.ToList())
                    if (between[grid].TryGetValue(other, out var d) && d < reach[other]) reach[other] = d;
                next = reach.Count == 0 ? null : reach.OrderBy(r => r.Value).ThenBy(r => r.Key).First().Key;
            }
        }
        return best;
    }

    /// <summary>Cheapest way to every node. A step costs the map it enters; maps already run are free.</summary>
    private static (Dictionary<Grid, int> Cost, Dictionary<Grid, Grid> Previous) Search(
        IReadOnlyDictionary<Grid, List<Grid>> graph, Dictionary<Grid, int> cost, List<Grid> open, HashSet<Grid> done)
    {
        var reached = new Dictionary<Grid, int>();
        var previous = new Dictionary<Grid, Grid>();
        var queue = new PriorityQueue<Grid, (int, Grid)>();
        foreach (var g in open) if (!done.Contains(g)) { reached[g] = cost[g]; queue.Enqueue(g, (cost[g], g)); }
        foreach (var g in done) { reached[g] = 0; queue.Enqueue(g, (0, g)); }
        while (queue.TryDequeue(out var at, out var priority))
        {
            if (priority.Item1 > reached[at] || !graph.TryGetValue(at, out var neighbours)) continue;
            foreach (var next in neighbours)
            {
                if (!cost.TryGetValue(next, out var step)) continue;
                var sum = reached[at] + (done.Contains(next) ? 0 : step);
                if (reached.TryGetValue(next, out var old) && old <= sum) continue;
                reached[next] = sum;
                previous[next] = at;
                queue.Enqueue(next, (sum, next));
            }
        }
        return (reached, previous);
    }
}
