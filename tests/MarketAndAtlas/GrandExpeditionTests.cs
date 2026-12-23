using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using static NotEnoughExiles2.Core.Game.GrandExpedition;
using Vec = System.Numerics.Vector2;

internal static class GrandExpeditionTests
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    private static ulong Rune(string name) =>
        RuneMonolithCatalog.Instance.TryFindRuneIndex(name, out var i) ? 1UL << i : throw new Exception(name);

    private static Choice Recipe(string rune, int size = 5, double ex = 1, string name = "Reward", ulong local = 0) =>
        Price(new(name, 1, size, rune, "", Rune(rune) | local, Rune(rune)), ex, 100);

    private static Site Station(params Choice[] choices) => new(choices.Max(c => c.Recipe.Size), false, true, choices);

    private static string Advice(Site site, double progress = 0, bool floor = false, ulong carried = 0) =>
        Describe(site, Choose(site, carried, progress, 0.1), progress, floor);

    public static void Run(Poe2Expedition.Snapshot sample)
    {
        var catalog = RuneMonolithCatalog.Instance;
        var state = new Poe2Live.MonolithState(true, 5, 14, 4, false, false, 6, "5SlotAstackofrandomcurrency1");
        var offer = catalog.Offers(state, 82).Single();
        Check(offer.SpreadMask == (Rune("Opulent") | Rune("Death")) && (offer.RuneMask & Rune("Tidal")) != 0,
            "The two highlighted slots differ from the anchor");
        Check(catalog.Offers(state with { SelectedRecipe = "unknown" }, 82).Count == 0 &&
              catalog.Offers(state with { SelectedRecipe = null }, 82).Count > 1, "Selections constrain the recipe list");

        double Score(string name) => Choose(Station(Recipe(name)), 0, 0, 0).Score;
        Check(Score("Opulent") > Score("Power") && Score("Power") == Score("Death") &&
              Score("Death") == Score("Bond") && Score("Bond") > Score("Oath") &&
              Score("Time") == Score("Oath") && Score("Time") == Score("Rebirth") &&
              Score("Rebirth") > Score("Ward") && Score("Sky") > Score("Fire"), "Guide tier ordering");

        var op = Recipe("Opulent", 4, 0);
        var power = Recipe("Power");
        var weak = Recipe("Fire");
        var options = Station(op, power);
        Check(Choose(options, 0, 0, 0.1).Added == Rune("Opulent") &&
              Choose(options, Rune("Opulent"), 0, 0.1).Added == Rune("Power") &&
              Choose(options, 0, 0, 0.1, Rune("Opulent")).Added == Rune("Power"), "No duplicate spread, including the same blast");
        Check(Advice(Station(weak)).StartsWith("Reroll") && Advice(Station(power)).StartsWith("Keep") &&
              Advice(Station(power), carried: Rune("Power")).Contains("duplicate") &&
              Advice(Station(Recipe("Rebirth"))).StartsWith("Reroll"), "Early five needs a useful purple or Opulent");
        Check(Advice(Station(Recipe("Fire", 6)), floor: true).StartsWith("Reroll") &&
              Advice(Station(Recipe("Fire", 7)), 1, true).StartsWith("Keep") &&
              Advice(Station(Recipe("Fire", 8, local: Rune("Opulent"))), 1).Contains("local Opulent"),
              "High-floor rerolls and late finishers");
        Check(Advice(Station(weak) with { Locked = true }).StartsWith("Selected") &&
              Advice(Station(weak) with { SlotsKnown = false }).StartsWith("Check"), "Unknown or locked slots never recommend reroll");
        var valuable = Recipe("Cold", 5, 100);
        Check(Choose(Station(op, valuable), 0, 0, 0).Choice == valuable &&
              !Recipe("Cold", 5, 99.99).Protected && Recipe("Cold", 5, 0, "Divine Orb").Protected &&
              !Price(weak.Recipe, 9, 1).Protected, "Protect one Divine, reject placeholder exchange rates");

        static Poe2Expedition.Target Target(uint id, Vec p, Site site) =>
            new(id, p, default, Poe2Expedition.TargetKind.Monolith, "", Site: site);
        var a = new Vec(145, 100);
        var b = new Vec(145, 165);
        var c = new Vec(210, 165);
        var route = sample with { Targets = [Target(1, a, options), Target(2, b, options),
            Target(3, c, Station(Recipe("Fire", 8)))], Remnants = [] };
        var cfg = new ExpeditionPlanner.Config { MaxSearchSeconds = 0.25f, SearchThreads = 1, PopulationSize = 20 };
        var result = ExpeditionPlanner.Evaluate(route, null, cfg, [a,b,c]);
        Check(result.Steps[0].Note.Contains("Opulent") && result.Steps[1].Note.Contains("Power") &&
              result.Steps[2].Note.StartsWith("Keep 8") && result.TotalMonolithEx == 2,
              "Use one recipe per station and report only its actual price");
        static Poe2Runeforge.RuneReward Row(string name, int count = 1) => new(count, name, 400, 100, 260, 40);
        static Poe2Expedition.MonolithInput Input(Vec grid, Site site) => new(grid, 0, "", false, site);
        var panelSite = Station(Recipe("Opulent", 4, 0, "Gold"), Recipe("Power", name: "Silver"));
        Poe2Runeforge.RuneReward[] rows = [Row("Silver"), Row("Gold")];
        Poe2Expedition.MonolithInput[] stations = [Input(a, panelSite), Input(b, panelSite)];
        Check(PanelAdvice(rows, stations, a, null, 0.5) is { Row: 1, Text: "Take | Opulent", Take: true } &&
              PanelAdvice(rows, stations, b, result, 0.5) is { Row: 0, Text: "Take | Power", Take: true },
              "Open panel uses the local choice without a plan and skips runes from earlier blasts");
        Check(PanelAdvice([Row("Gold"), Row("Gold")], stations, a, result, 0.5) is { Row: null, Take: true } &&
              PanelAdvice([Row("Reward")], [Input(a, options)], a, null, 0.5) is { Row: null, Take: true } &&
              PanelAdvice([Row("Gold", 2)], stations, a, result, 0.5) == null &&
              PanelAdvice(rows, stations, c, result, 0.5) == null &&
              PanelAdvice([], stations, a, result, 0.5) == null, "No guessed row, distant station or closed panel advice");
        Check(PanelAdvice([Row("Random Currency", 5)], [Input(a, Station(Price(offer, 0, 0)))], a, null, 0.5)
            is { Row: 0, Text: "Take | Opulent/Death" }, "Description-only stack and both spread modifiers");
        Check(PanelAdvice([Row("Reward")], [Input(a, Station(weak))], a, null, 0.5)
            is { Take: false, Text: "Reroll | Fire" } &&
            PanelAdvice([Row("Reward")], [Input(a, Station(power) with { SlotsKnown = false })], a, null, 0.5)
            is { Take: false, Text: "Check | slots unknown" }, "Preserve reroll and unknown slot guidance");

        Check(result.TotalScore > ExpeditionPlanner.Evaluate(route, null, cfg, [c,b,a]).TotalScore,
            "Building spread before a large remnant beats the reverse route");
        var changed = route with { Targets = [Target(1, a, Station(weak)), ..route.Targets.Skip(1)] };
        Check(Changed(route, changed) && !Changed(route, route with { Targets = [Target(1, a, Station(op, power)), ..route.Targets.Skip(1)] }),
            "React to rerolls, ignore identical rereads");
        var solved = ExpeditionPlanner.SolveAsync(route, null, cfg).GetAwaiter().GetResult();
        Check(solved.Steps.Count == 3 && solved.Steps[0].Note.Contains("Opulent") &&
              solved.TotalScore >= result.TotalScore && solved.TotalWarningsHit == 0, "Solver prioritizes unpriced early Opulent");
        var pair = route with { TotalExplosives = 1, RemainingExplosives = 1,
            Targets = [Target(1, a, Station(op)), Target(2, new(145, 150), Station(valuable))] };
        var sibling = new Vec(145, 150);
        var joint = ExpeditionPlanner.Evaluate(pair with { Targets = [Target(1, a, panelSite), Target(2, sibling, panelSite)] },
            null, cfg, [new Vec(145, 125)]);
        Check(PanelAdvice(rows, [Input(a, panelSite), Input(sibling, panelSite)], sibling, joint, 0.5)
            is { Row: 0, Text: "Take | Power" }, "Two stations under one charge receive independent advice");
        var immediate = false;
        var both = ExpeditionPlanner.SolveAsync(pair, null, cfg,
            onBest: p => immediate |= p.Running && p.Iterations == 1 && p.Steps.Count == 1).GetAwaiter().GetResult();
        Check(immediate, "Publish the first valid route while the search continues");
        var extra = pair with { TotalExplosives = 4, RemainingExplosives = 4 };
        Check(ExpeditionPlanner.SolveAsync(extra, null, cfg).GetAwaiter().GetResult().Steps.Count == 1,
            "Do not draw unused charges after the last station");
        Check(both.Steps.Single().NewLoot == 2 && both.TotalMonolithEx == 100, "One safe midpoint covers two stations");
        const string model = "Metadata/Terrain/Doodads/Leagues/Expedition/ChestMarkers/ChestCurrency.ao";
        Check(Poe2Expedition.ClassifyMarker(model, "RewardChestCurrencyRare") == Poe2Expedition.TargetKind.ChestCurrencyRare &&
              Poe2Expedition.ClassifyMarker(model, "RewardChestCurrency") == Poe2Expedition.TargetKind.ChestCurrency &&
              Poe2Expedition.ClassifyMarker(model, "RewardChestCurrencyRareUnknown") == Poe2Expedition.TargetKind.ChestCurrency &&
              Poe2Expedition.ClassifyMarker("chestmarker3_set.ao") == Poe2Expedition.TargetKind.ChestOther,
              "Only the specific rare currency icon earns the bonus");
        var regular = new Poe2Expedition.Target(3, a, default, Poe2Expedition.TargetKind.ChestCurrency, model);
        var gold = regular with { Id = 4, Grid = b, Kind = Poe2Expedition.TargetKind.ChestCurrencyRare };
        var boxes = pair with { Targets = [regular, gold] };
        var normal = ExpeditionPlanner.Evaluate(boxes, null, cfg, [a]);
        var rare = ExpeditionPlanner.SolveAsync(boxes, null, cfg).GetAwaiter().GetResult();
        Check(normal.TotalScore == cfg.ChestCurrencyWeight && normal.Steps.Single().Note == "" &&
              rare.TotalScore == normal.TotalScore + 24 && rare.Steps.Single().Note == "Rare currency chest" &&
              rare.TotalMonolithEx == 0, "Prioritize the gold box without inflating reward prices");
        Check(ExpeditionPlanner.Evaluate(boxes, null, new() { ChestCurrencyWeight = 0 }, [b]).TotalScore == 0 &&
              Changed(boxes with { Targets = [regular] }, boxes) && !Changed(boxes, boxes),
              "Respect disabled chests and refresh on discovery");
        var combo = pair with { Targets = [pair.Targets[0], gold with { Grid = new(145, 150) }] };
        var shared = ExpeditionPlanner.SolveAsync(combo, null, cfg).GetAwaiter().GetResult().Steps.Single();
        Check(shared.Note.Contains("Opulent") && shared.Note.Contains("Rare currency chest"),
              "Include a gold box and Opulent together when safe");
        var risky = boxes with { Remnants = [new(5, b, default, [])] };
        var avoid = ExpeditionPlanner.SolveAsync(risky, null, cfg).GetAwaiter().GetResult();
        Check(avoid.TotalScore <= normal.TotalScore && avoid.Steps.All(s => Vec.Distance(s.Grid, b) > 31.5f),
              "A rare currency chest never overrides a warning");

        // Both landing cells and the midpoint are clear. A wall near the start still breaks the link.
        var terrain = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1, 240 * 200).ToArray(), 240, 200);
        for (int y = 0; y < terrain.Height; y++) terrain.Walkable[y * terrain.Width + 117] = 0;
        var across = new Vec(180, 100);
        var walled = pair with { Targets = [Target(1, across, Station(valuable))] };
        Check(ExpeditionPlanner.Evaluate(walled, terrain, cfg, [across]).Steps.Count == 0,
            "A fixed route cannot be refreshed across an intervening wall");
        var blocked = ExpeditionPlanner.SolveAsync(walled, terrain, cfg).GetAwaiter().GetResult();
        Check(blocked.Steps.Count == 0, "No high-value seed or mutation can jump a solid wall");

        for (int y = 118; y <= 160; y++) terrain.Walkable[y * terrain.Width + 117] = 1;
        var via = new Vec(110, 140);
        Check(ExpeditionPlanner.Evaluate(walled, terrain, cfg, [via, across]).Steps.Count == 2 &&
              ExpeditionPlanner.Evaluate(walled, terrain, cfg, [new(110, 100), across]).Steps.Count == 0,
            "Allow a detour through an opening and check every later link");

        // A diagonal can clip a cell even when the cell-center raster line misses it.
        var diagonal = walled with { DetonatorGrid = new(100.5f, 100.5f) };
        terrain.Walkable[101 * terrain.Width + 100] = 0;
        Check(ExpeditionPlanner.Evaluate(diagonal, terrain, cfg, [new(110, 125)]).Steps.Count == 0,
            "Fractional start must not skip the first crossed cell");
        terrain.Walkable[100 * terrain.Width + 101] = 0;
        Check(ExpeditionPlanner.Evaluate(diagonal, terrain, cfg, [new(110, 110)]).Steps.Count == 0 &&
              ExpeditionPlanner.Evaluate(diagonal, terrain, cfg, [new(100, 80)]).Steps.Count == 1,
            "No diagonal squeeze between blocked cells, clear vertical link remains valid");

        var guarded = pair with { Remnants = [new(5, a, default, [])] };
        var safe = ExpeditionPlanner.SolveAsync(guarded, null, cfg).GetAwaiter().GetResult();
        Check(safe.Steps.All(s => Vec.Distance(s.Grid, a) > 31.5f), "Never chase Opulent through an unresolved warning");

        static bool[] NextFlags(params bool[] placed) =>
            ExpeditionStepMark.MarkNext(placed.Select((p, i) => new ExpeditionStepMark(i + 1, default, default, p)).ToArray())
                .Select(s => s.Next).ToArray();
        Check(NextFlags(false, false).SequenceEqual([true, false]), "First step is next");
        Check(NextFlags(true, false).SequenceEqual([false, true]), "Placed first step advances next");
        Check(NextFlags(false, true).SequenceEqual([true, false]), "Next is the first unplaced step");
        Check(NextFlags(true, true).All(n => !n), "No next step when all are placed");
        Check(NextFlags().Length == 0, "No next step for an empty route");
    }
}
