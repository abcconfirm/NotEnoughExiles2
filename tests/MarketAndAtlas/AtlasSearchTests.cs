using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using Grid = (int X, int Y);
using Node = NotEnoughExiles2.Core.Game.Poe2Atlas.AtlasNodeLive;

internal static class AtlasSearchTests
{
    public static void Run(Action<bool, string> check)
    {
        static Node Map(int x, string name = "Sun Temple") => default(Node) with
        {
            GridX = x, MapName = name, MapCode = "MapTemple", Kind = "Normal", Biome = 8,
            Tags = ["Breach", "Powerful Map Boss"]
        };
        Node[] nodes = [Map(0, "Pit") with { Accessible = true }, Map(2), Map(1), Map(-1),
            Map(3) with { Completed = true }, Map(4), Map(5) with { Tags = [] }];
        Dictionary<Grid, List<Grid>> graph = new()
        {
            [(0, 0)] = [(-1, 0), (1, 0)], [(-1, 0)] = [(0, 0)],
            [(1, 0)] = [(0, 0), (2, 0)], [(2, 0)] = [(1, 0)],
            [(4, 0)] = [(5, 0)], [(5, 0)] = [(4, 0)]
        };
        int solves = 0;
        Dictionary<Grid, List<Grid>> Routes(IReadOnlyCollection<Grid> sources, IReadOnlyCollection<Grid> goals)
        {
            solves++;
            return Poe2Atlas.RoutesFromSources(graph, sources, goals);
        }

        var search = new AtlasSearch();
        search.Set(new("   "));
        check(search.Update(nodes, null, 1, true, Routes).Target == null && solves == 0, "Empty query skips routing");
        search.Set(new("TEM  bre BoSS"));
        var result = search.Update(nodes, (2, 0), 1, true, Routes);
        check(result.Rows.Select(m => m.GridX).SequenceEqual([-1, 1, 2, 4]) &&
            result.Rows.Select(m => m.Hops).SequenceEqual(new int?[] { 1, 1, 2, null }) &&
            result.Rows[0].City == "Vaal City", "Map and content fragments, completed excluded, ties by grid, unreachable last");
        check(result.Target == (-1, 0) && result.Path.SequenceEqual([(0, 0), (-1, 0)]),
            "Nearest match uses accessible frontier even with a current marker");
        var fogged = result.Active.Mark(nodes[3] with { Element = 123, Visible = false }, ["icon"]);
        check(fogged is { Selected: true, Visible: false, Color: "#74D7FF", ArrowColor: "#74D7FF",
            Label: "Sun Temple - 1 map", ArrowLabel: "Sun Temple - 1 map", ContentIcons: ["icon"] } &&
            fogged.Element == 123, "Fogged targets keep live elements and icons with matching ring and arrow labels");
        check(search.Update(nodes, (2, 0), 1, true, Routes) == result && solves == 1, "Unchanged search reuses routes");
        search.Set(new("sun", 2, 0));
        var pin = search.Update(nodes, null, 1, true, Routes);
        check(pin.Target == (2, 0) && pin.Path.SequenceEqual([(0, 0), (1, 0), (2, 0)]), "Explicit pin overrides nearest");
        search.Close();
        check(search.Current.Rows == null && search.Current.Path == null, "Closing drops stale results and route");
        nodes[1] = nodes[1] with { Completed = true };
        check(search.Update(nodes, null, 1, true, Routes).Input.Query == "", "Pinned completion clears after reopening");
        check(AtlasSearch.Find(result, [Map(-1) with { Completed = true }, Map(1)], null, Routes).Input.Query == "",
            "Completing an automatic target clears instead of switching");
        search.Set(new("bre"));
        check(search.Update(nodes, null, 1, true, Routes).Rows[0].Hops == 0, "Accessible content match needs no hops");
        search.Set(new("sun", 4, 0));
        check(search.Update(nodes, null, 1, true, Routes) is { Target: (4, 0), Path: null }, "No invented path to disconnected pin");
        var missing = search.Update([Map(4, "Pit"), Map(1)], null, 2, true, Routes);
        check(missing.Active == null && missing.Path == null, "Reused pin grid with a different map cannot take over a saved rule");
        var stale = search.Update(nodes, null, 3, true, (sources, goals) =>
        {
            search.Set(new(""));
            return Routes(sources, goals);
        });
        check(stale.Pending && stale.Input.Query == "" && stale.Target == null && stale.Path == null,
            "Clearing during a solve prevents stale publication");
        search.Close();
        check(!search.Current.Pending, "Missing nodes release a pending dashboard request");
        search.Set(new("temple"));
        var many = Enumerable.Range(0, 2400).Select(x => Map(x) with { Accessible = x == 2399 }).ToArray();
        var last = search.Update(many, null, 3, true, Routes);
        check(last.Rows.Length == many.Length && last.Target == (2399, 0), "Nearest match beyond the inspection list limit");
        var regular = Enumerable.Range(1, 35).ToDictionary(i => (i, 0), i => new List<Grid> { (0, 0), (i, 0) });
        var drawn = Poe2Atlas.RoutesToDraw(regular, new HashSet<Grid> { (35, 0) }, 1, 30, pin.Path).ToList();
        check(drawn.Count == 32 && drawn[^2].Key == (35, 0) && drawn[^1].Value == pin.Path &&
            drawn.Count(r => r.Key == pin.Target) == 1, "Search drawn once above capped ordinary routes and Crux, regardless of hop limit");
    }
}
