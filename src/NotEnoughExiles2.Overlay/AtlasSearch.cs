using NotEnoughExiles2.Core.Game;
using Grid = (int X, int Y);
using Node = NotEnoughExiles2.Core.Game.Poe2Atlas.AtlasNodeLive;

namespace NotEnoughExiles2.Overlay;

public sealed class AtlasSearch
{
    public const string Color = "#74D7FF";
    public sealed record Request(string Query, int? GridX = null, int? GridY = null)
    {
        public Grid? Pin => GridX is int x && GridY is int y ? (x, y) : null;
        public bool Valid => Query is { Length: <= 96 } && !Query.Any(char.IsControl) &&
            ((GridX == null && GridY == null) || (!string.IsNullOrWhiteSpace(Query) &&
                GridX is >= -1000000 and <= 1000000 && GridY is >= -1000000 and <= 1000000));
    }

    public sealed record Match(int GridX, int GridY, string Name, IReadOnlyList<string> Tags, string? City, int? Hops)
    {
        public AtlasMark Mark(in Node node, IReadOnlyList<string>? icons)
        {
            var distance = Hops is int count ? $"{count} {(count == 1 ? "map" : "maps")}" : "unreachable";
            var label = $"{Name} - {distance}";
            return new AtlasMark(node.X, node.Y, true, node.HasContent, false, node.Unlocked, node.Biome, node.IconType,
                label, Color, label, Color, true, node.Element, icons, node.Visible);
        }
    }

    public sealed record Result(Request Input, Grid? Target = null, Match[]? Rows = null, List<Grid>? Path = null,
        Match? Active = null, int Revision = 0, int? Signature = null, bool Ready = false, bool Pending = false);

    private Result _current = new(new(""));
    public Result Current => Volatile.Read(ref _current);

    public void Set(Request input)
    {
        while (true)
        {
            var old = Current;
            var next = new Result(input, input.Pin, Revision: old.Revision + 1, Pending: old.Signature != null || old.Pending);
            if (ReferenceEquals(Interlocked.CompareExchange(ref _current, next, old), old)) return;
        }
    }

    public void Close()
    {
        var old = Current;
        if (old.Signature != null || old.Pending)
            Interlocked.CompareExchange(ref _current, new Result(old.Input, old.Target, Revision: old.Revision + 1), old);
    }

    // Only the world thread solves routes. A concurrent dashboard edit always wins over a late solve.
    public Result Update(IReadOnlyList<Node> nodes, Grid? current, int signature, bool resolved,
        Func<IReadOnlyCollection<Grid>, IReadOnlyCollection<Grid>, Dictionary<Grid, List<Grid>>> routes)
    {
        var old = Current;
        if (old.Signature == signature) return old;
        var next = Find(old, nodes, current, routes) with
        {
            Revision = old.Revision + 1, Signature = signature, Ready = resolved
        };
        Interlocked.CompareExchange(ref _current, next, old);
        return Current;
    }

    public static Result Find(Result old, IReadOnlyList<Node> nodes, Grid? current,
        Func<IReadOnlyCollection<Grid>, IReadOnlyCollection<Grid>, Dictionary<Grid, List<Grid>>> routes)
    {
        if (string.IsNullOrWhiteSpace(old.Input.Query) ||
            old.Target is { } previous && nodes.Any(n => n.Grid == previous && n.Completed))
            return new(new(""));

        var words = old.Input.Query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var matches = nodes.Where(n => !n.Completed && words.All(word =>
            n.MapName.Contains(word, StringComparison.OrdinalIgnoreCase) ||
            n.Tags.Any(tag => tag.Contains(word, StringComparison.OrdinalIgnoreCase)))).ToList();
        var paths = routes(Poe2Atlas.RouteSources(nodes, current), matches.Select(n => n.Grid).ToList());
        var rows = matches.Select(n => new Match(n.GridX, n.GridY,
                n.MapName.Length > 0 ? n.MapName : n.MapCode.Length > 0 ? n.MapCode : "Unknown map", n.Tags, n.CityLabel(n.CityRule),
                paths.TryGetValue(n.Grid, out var path) ? Poe2Atlas.Hops(path) : n.Accessible ? 0 : null))
            .OrderBy(m => m.Hops ?? int.MaxValue).ThenBy(m => m.GridX).ThenBy(m => m.GridY).ToArray();
        var active = old.Input.Pin is { } pin ? rows.FirstOrDefault(m => (m.GridX, m.GridY) == pin) : rows.FirstOrDefault();
        if (active == null) return new(old.Input, old.Target, rows);
        Grid target = (active.GridX, active.GridY);
        return new(old.Input, target, rows, paths.GetValueOrDefault(target), active);
    }
}
