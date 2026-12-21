using POE2Radar.Core.Game;
using static POE2Radar.Core.Game.GrandExpedition;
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
        var immediate = false;
        var both = ExpeditionPlanner.SolveAsync(pair, null, cfg,
            onBest: p => immediate |= p.Running && p.Iterations == 1 && p.Steps.Count == 1).GetAwaiter().GetResult();
        Check(immediate, "Publish the first valid route while the search continues");
        var extra = pair with { TotalExplosives = 4, RemainingExplosives = 4 };
        Check(ExpeditionPlanner.SolveAsync(extra, null, cfg).GetAwaiter().GetResult().Steps.Count == 1,
            "Do not draw unused charges after the last station");
        Check(both.Steps.Single().NewLoot == 2 && both.TotalMonolithEx == 100, "One safe midpoint covers two stations");
        var guarded = pair with { Remnants = [new(5, a, default, [])] };
        var safe = ExpeditionPlanner.SolveAsync(guarded, null, cfg).GetAwaiter().GetResult();
        Check(safe.Steps.All(s => Vec.Distance(s.Grid, a) > 31.5f), "Never chase Opulent through an unresolved warning");
    }
}
