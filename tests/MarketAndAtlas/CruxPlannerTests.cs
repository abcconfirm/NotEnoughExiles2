#nullable enable
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using Grid = (int X, int Y);
using Node = NotEnoughExiles2.Core.Game.Poe2Atlas.AtlasNodeLive;

internal static class CruxPlannerTests
{
    public static void Run(Action<bool, string> check)
    {
        static Node Map(int x, bool open = false, string kind = "Normal", bool content = false) => default(Node) with
            { GridX = x, MapName = $"Map {x}", MapCode = "MapTest", Kind = kind, Accessible = open, Tags = content ? ["Breach"] : [] };
        static Node Crux(int x, bool open = false, bool done = false) => default(Node) with
            { GridX = x, MapName = "Crux of Nothingness", MapCode = Poe2Atlas.CruxCode, Kind = "Crux", Accessible = open, Completed = done, Tags = [] };
        static Dictionary<Grid, List<Grid>> Graph(params int[][] chains)
        {
            var graph = new Dictionary<Grid, List<Grid>>();
            foreach (var chain in chains)
                for (var i = 1; i < chain.Length; i++)
                    foreach (var (a, b) in new[] { (chain[i - 1], chain[i]), (chain[i], chain[i - 1]) })
                    {
                        if (!graph.TryGetValue((a, 0), out var list)) graph[(a, 0)] = list = [];
                        list.Add((b, 0));
                    }
            return graph;
        }
        static string Order(CruxPlanner.Plan plan) => string.Join(" ", plan.Stops.Select(s => $"{s.Grid.X}:{s.Maps.Count}/{s.Group}"));

        // A lone Crux 3 maps away, and a group of three that starts 4 maps away.
        var nodes = new[] { Map(0, true), Map(1), Map(2), Crux(10), Map(3), Map(4), Map(5), Crux(20), Crux(21), Map(6), Crux(22) };
        var graph = Graph([0, 1, 2, 10], [0, 3, 4, 5, 20, 21, 6, 22]);
        var plan = CruxPlanner.Solve(nodes, graph);
        check(Order(plan) == "20:4/1 21:0/1 22:1/1 10:2/2", "A connected group beats a closer single Crux: " + Order(plan));
        check(plan.Start == (0, 0) && plan.Stops[^1].Total == 7 && plan.Stops[0].Maps[0] == "Map 0",
            "Shared maps count once and the first map is accessible");
        check(plan.Stops[2].Path.SequenceEqual([(21, 0), (6, 0), (22, 0)]) && plan.Stops.Take(3).All(s => s.Draw) && !plan.Stops[3].Draw,
            "A later stop continues from the plan, and later groups are not drawn");
        check(plan.Stops[0].Label == "1. Crux - 4 maps" && plan.Stops[1].Label == "2. Crux - ready" && plan.Stops[2].Label == "3. Crux - 1 map",
            "Crux labels");

        var near = CruxPlanner.Solve([Map(0, true), Crux(10), Map(1), Map(2), Map(3), Crux(20), Crux(21)],
            Graph([0, 10], [0, 1, 2, 3, 20, 21]));
        check(Order(near) == "10:1/1 20:3/2 21:0/2", "A Crux one map away comes before a distant pair: " + Order(near));

        var ready = CruxPlanner.Solve([Map(0, true), Crux(10, open: true), Crux(20)], Graph([10, 0, 20]));
        check(ready.Start == null && ready.Stops[0] is { Grid.X: 10, Maps.Count: 0, Path.Count: 1 }, "A ready Crux comes first without a map");

        var locked = CruxPlanner.Solve([Map(0, true), Map(1) with { Completed = true }, Crux(10), Crux(20), Crux(30, done: true)],
            Graph([0, 1, 10], [0, 20]));
        check(Order(locked) == "20:1/1" && locked.Unreachable == 1, "Finished maps are no shortcut, finished Crux nodes are ignored");

        var progress = new CruxPlanner.Memory();
        var routes = Graph([0, 1, 10], [2, 20]);
        var before = progress.Solve([Map(0, true), Map(1), Map(2, true), Crux(10), Crux(20), Crux(30, open: true)], routes);
        check(before.Stops.Any(s => s.Grid.X == 10 && s.Maps.Count == 2), "Two-map Crux route before completion");
        var after = progress.Solve([Crux(10, done: Poe2Atlas.IsCompleted(0x1F))], routes);
        check(Order(after) == "30:0/1 20:1/2" && after.Unreachable == 0,
            "Extra flags on a completed Crux retire its route and preserve the ready and one-map stops");
        check(Poe2Atlas.IsCompleted(0x03) && Poe2Atlas.IsCompleted(0x07) && !Poe2Atlas.IsCompleted(0x10) &&
            !Poe2Atlas.IsCompleted(0x11) && !Poe2Atlas.IsCompleted(0x02), "Atlas completion requires both low bits");

        var tie = CruxPlanner.Solve([Map(0, true), Map(1, kind: "Citadel"), Map(2), Map(3, content: true), Crux(10)],
            Graph([0, 1, 10], [0, 2, 10], [0, 3, 10]));
        check(tie.Stops[0].Path[1] == (3, 0), "Equal routes prefer content and avoid hard boss maps");
        var memory = new CruxPlanner.Memory();
        memory.Solve(nodes, graph);
        var part = memory.Solve([Map(0) with { Completed = true }, Map(1, true), Map(3, true), Map(2), Map(99) with { MapCode = "" }],
            Graph([0, 1, 2], [0, 3]));
        check(Order(part) == "20:3/1 21:0/1 22:1/1 10:2/2" && memory.Find((22, 0)) != null && memory.Find((99, 0)) == null,
            "Unloaded regions stay in the plan with the new progress: " + Order(part));
        var switched = memory.Solve([Map(0, true) with { MapCode = "MapOther" }, Map(1) with { MapCode = "MapOther" }, Crux(50)], Graph([0, 1, 50]));
        check(Order(switched) == "50:2/1", "Another character's Atlas replaces the memory");
        check(CruxPlanner.Solve([Map(0, true)], Graph([0, 1])).Stops.Count == 0 && CruxPlanner.Solve([], new Dictionary<Grid, List<Grid>>()).Stops.Count == 0,
            "No Crux, no plan");
    }
}
