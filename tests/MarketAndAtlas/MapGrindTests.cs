#nullable enable
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Grind;
using POE2Radar.Overlay.Pricing;

internal static class MapGrindTests
{
    public static void Run(Action<bool, string> check)
    {
        // Repo world-area classification: only Map* endgame codes are runs; towns/hideouts/campaign excluded.
        check(MapGrindTracker.ClassifyArea("MapRavine") == GrindAreaKind.Map, "Map* is a real map");
        check(MapGrindTracker.ClassifyArea("MapOasis") == GrindAreaKind.Map, "Second map code is a real map");
        check(MapGrindTracker.ClassifyArea("MapHideoutShoreline_Claimable") == GrindAreaKind.TownHideout &&
              MapGrindTracker.ClassifyArea("HideoutShoreline") == GrindAreaKind.TownHideout &&
              MapGrindTracker.ClassifyArea("P1_Town") == GrindAreaKind.TownHideout &&
              MapGrindTracker.ClassifyArea("G1_town") == GrindAreaKind.TownHideout,
            "Claimable hideout maps, Hideout*, and town codes are town/hideout, not maps");
        check(MapGrindTracker.ClassifyArea("G1_2") == GrindAreaKind.Other &&
              MapGrindTracker.ClassifyArea("Delirium_Act1Town") == GrindAreaKind.Other &&
              MapGrindTracker.ClassifyArea("ExpeditionLogBook_Wastes") == GrindAreaKind.Other,
            "Campaign, town-named event zones and logbook areas are neither maps nor town/hideout");
        check(!new POE2Radar.Overlay.Config.GrindSettings().Enabled, "Grind tracker is off by default");

        var prices = new Dictionary<string, (double ex, string category, int qty)>
        {
            ["Divine Orb"] = (100, "Currency", 100),
            ["Unique"] = (4, "UniqueWeapons", 100),
        };
        var uniqueFloor = 5.0;
        PriceResult? Price(GroundItemObservation o) =>
            o.Name is { Length: > 0 } name && prices.TryGetValue(name, out var p)
                ? new PriceResult(name, p.ex, p.qty, p.category)
                : null;
        double Floor(string group) => group switch { "Uniques" => uniqueFloor, "Currency" => 1, _ => 1 };
        GroundItemObservation Obs(uint id, string? name, int stack = 1,
            Poe2Live.Rarity rarity = Poe2Live.Rarity.Normal, string? art = null) =>
            new(id, name, art, true, rarity, stack);

        // Fixture: duplicate entity ids, unpriced items, price/stack/floor changes, zone change,
        // repeated town/hideout, re-entry without double counting.
        var tracker = new MapGrindTracker();
        tracker.Update(1, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 0, true, Price, Floor, 2);
        var snap = tracker.Snapshot(0);
        check(snap.ActiveMap is { Code: "MapRavine", Name: "Ravine", Level: 65, DurationMs: 0, ItemCount: 1, ValueExalted: 100 },
            "Initial map row records name/code/level, price and zero timer");
        check(snap.CompletedMaps == 0 && snap.LastMap is null && snap.BestMap is null,
            "In-progress map is not completed and has no last/best yet");

        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb"), Obs(2, "Unknown", 3), Obs(1, "Divine Orb")], 10_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(10_000);
        check(snap.ActiveMap is { DurationMs: 10_000, ItemCount: 1, ValueExalted: 100 },
            "Duplicate entity id counts once and unpriced item is excluded");
        check(snap.OverallMs == 10_000 && snap.MapMs == 10_000 && snap.TownHideoutMs == 0 &&
              Math.Abs(snap.ExPerHourMap - 36_000) < 0.01,
            "Live map timer and Ex/h in-map use the in-progress duration");

        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(2, "Unknown", 3)], 20_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(20_000);
        check(snap.ActiveMap is { ItemCount: 1, ValueExalted: 300 } &&
              snap.TopDrops.Single() is { Name: "Divine Orb", Stack: 3, Exalted: 300 },
            "Stack change updates the same entity-id entry instead of double counting");

        prices["Unknown"] = (12.5, "Currency", 100);
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(3, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            25_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(25_000);
        check(snap.ActiveMap is { ItemCount: 2 } && Math.Abs(snap.ActiveMap.ValueExalted - 337.5) < 0.001 &&
              snap.ActiveMap.TopDrops.Count == 2 && snap.ActiveMap.TopDrops[1] is { Name: "Unknown", Stack: 3 },
            "Late-resolved price updates the stored entry; unique below its floor stays excluded");

        prices["Divine Orb"] = (200, "Currency", 100);
        uniqueFloor = 3;
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 2), Obs(2, "Unknown", 2), Obs(3, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            30_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(30_000);
        check(snap.ActiveMap is { ItemCount: 3 } && Math.Abs(snap.ActiveMap.ValueExalted - 429) < 0.001 &&
              snap.TopDrops.Select(d => d.Name).SequenceEqual(["Divine Orb", "Unknown", "Unique"]) &&
              Math.Abs(snap.ExPerHourMap - 51_480) < 0.01,
            "Changed price, stack and configurable floor update the active map row and Ex/h");

        // Zone change finalizes the run (including the elapsed delta) even with drops.
        tracker.Update(2, "G1_town", null, 15, [], 40_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(40_000);
        check(snap.ActiveMap is null && snap.CompletedMaps == 1 && snap.Maps.Count == 1 &&
              snap.Maps[0] is { Code: "MapRavine", DurationMs: 40_000, Active: false, Completed: true, ItemCount: 3 } &&
              Math.Abs(snap.Maps[0].ValueExalted - 429) < 0.001 &&
              snap.LastMap?.Hash == 1 && snap.BestMap?.Hash == 1,
            "Hash change finalizes the map row, completed count, last and best map");

        tracker.Update(2, "G1_town", null, 15, [], 50_000, true, Price, Floor, 2);
        tracker.Update(3, "HideoutShoreline", null, 65, [], 55_000, true, Price, Floor, 2);
        tracker.Update(3, "HideoutShoreline", null, 65, [], 60_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(60_000);
        check(snap.CompletedMaps == 1 && snap.Maps.Count == 1 && snap.ActiveMap is null &&
              snap.MapMs == 40_000 && snap.TownHideoutMs == 20_000 && snap.OverallMs == 60_000,
            "Repeated town and hideout visits only accumulate town/hideout and overall time");

        // Re-entering the same map hash resumes its row without a second completed count or item count.
        tracker.Update(1, "MapRavine", null, 65, [], 70_000, true, Price, Floor, 2);
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 2), Obs(2, "Unknown", 2), Obs(3, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            80_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(80_000);
        check(snap.ActiveMap is { Hash: 1, Active: true, Completed: true, DurationMs: 50_000, ItemCount: 3 } &&
              snap.CompletedMaps == 1 && snap.Maps.Count == 1 &&
              Math.Abs(snap.Maps[0].ValueExalted - 429) < 0.001 &&
              Math.Abs(snap.ExPerHourMap - 30_888) < 0.01 && Math.Abs(snap.ExPerHourOverall - 19_305) < 0.01,
            "Same-hash map re-entry resumes time and drops without double counting completed maps");

        tracker.Update(4, "P1_Town", null, 64, [], 85_000, true, Price, Floor, 2);
        snap = tracker.Snapshot(85_000);
        check(snap.CompletedMaps == 1 && snap.Maps.Count == 1 && snap.Maps[0].DurationMs == 55_000 &&
              snap.MapMs == 55_000 && snap.TownHideoutMs == 30_000 && snap.OverallMs == 85_000,
            "Re-entered map remains one completed run and town time resumes cleanly");

        // Zero-drop maps still finalize on hash change; campaign time is not a map row.
        var zero = new MapGrindTracker();
        zero.Update(10, "MapRavine", null, 65, [], 1_000, true, Price, Floor, 2);
        zero.Update(11, "MapOasis", null, 65, [], 11_000, true, Price, Floor, 2);
        var zs = zero.Snapshot(11_000);
        check(zs.CompletedMaps == 1 && zs.Maps.Count == 2 &&
              zs.Maps[0] is { Code: "MapRavine", DurationMs: 10_000, ItemCount: 0, ValueExalted: 0, Completed: true } &&
              zs.Maps[1] is { Code: "MapOasis", Active: true, ItemCount: 0, ValueExalted: 0 } &&
              zs.LastMap?.Hash == 10,
            "Zero-drop map finalizes on hash change and leaves a zero-value row");
        zero.Update(12, "G1_2", null, 5, [], 21_000, true, Price, Floor, 2);
        zs = zero.Snapshot(21_000);
        check(zs.CompletedMaps == 2 && zs.Maps.Count == 2 && zs.TotalLootExalted == 0 &&
              zs.Maps[1] is { Completed: true, DurationMs: 10_000, Active: false } && zs.LastMap?.Hash == 11,
            "Second zero-drop map finalizes too; campaign switch adds no map row");
        zero.Update(12, "G1_2", null, 5, [], 26_000, true, Price, Floor, 2);
        zs = zero.Snapshot(26_000);
        check(zs.OtherMs == 5_000 && zs.MapMs == 20_000 && zs.OverallMs == 25_000,
            "Campaign time is tracked separately from map time");

        // Reset mid-map clears the session and restarts the same map fresh.
        var reset = new MapGrindTracker();
        reset.Update(20, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 1_000, true, Price, Floor, 2);
        reset.Update(20, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 11_000, true, Price, Floor, 2);
        check(reset.Snapshot(11_000).ActiveMap is { DurationMs: 10_000, ValueExalted: 100 },
            "Mid-map state exists before reset");
        reset.Reset();
        var cleared = reset.Snapshot(20_000);
        check(cleared.OverallMs == 0 && cleared.CompletedMaps == 0 && cleared.ActiveMap is null &&
              cleared.Maps.Count == 0 && cleared.TotalLootExalted == 0,
            "Reset clears active map, rows, totals and live timer");
        reset.Update(20, "MapRavine", null, 65, [], 21_000, true, Price, Floor, 2);
        var fresh = reset.Snapshot(21_000);
        check(fresh.ActiveMap is { DurationMs: 0, ItemCount: 0, ValueExalted: 0 } &&
              fresh.CompletedMaps == 0 && fresh.Maps.Count == 1,
            "Same map restarts at zero after a mid-map reset");
        reset.Update(20, "MapRavine", null, 65, [], 31_000, true, Price, Floor, 2);
        reset.Update(21, "G1_town", null, 15, [], 36_000, true, Price, Floor, 2);
        var ended = reset.Snapshot(36_000);
        check(ended.CompletedMaps == 1 && ended.Maps.Count == 1 &&
              ended.Maps[0] is { DurationMs: 15_000, ItemCount: 0, ValueExalted: 0, Completed: true } &&
              ended.LastMap?.Hash == 20 && ended.TotalLootExalted == 0,
            "Post-reset map finalizes normally with no old drops");

        // Disabled/pause keeps idle gaps out of the live timer and totals.
        var pause = new MapGrindTracker();
        pause.Update(30, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 1_000, true, Price, Floor, 2);
        pause.Update(30, "MapRavine", null, 65, null, 11_000, false, Price, Floor, 2);
        check(pause.Snapshot(20_000).ActiveMap is { DurationMs: 10_000 },
            "Disabling pauses accumulation and stops the live timer");
        pause.Update(30, "MapRavine", null, 65, null, 30_000, true, Price, Floor, 2);
        pause.Update(30, "MapRavine", null, 65, null, 40_000, true, Price, Floor, 2);
        check(pause.Snapshot(40_000).ActiveMap is { DurationMs: 20_000 },
            "Re-enabling resumes from the new tick without counting the disabled gap");

        // Thread-safe snapshot/reset smoke (exercised without live game/API/UI).
        var threaded = new MapGrindTracker();
        threaded.Update(40, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 0, true, Price, Floor, 2);
        Parallel.For(0, 64, i =>
        {
            if (i % 16 == 0) threaded.Reset();
            else _ = threaded.Snapshot(i * 1000);
        });
        check(threaded.Snapshot(64_000).CompletedMaps >= 0, "Concurrent snapshots and resets complete safely");

        // Offline formatting fixture: PriceBook.Format(0) stays empty for unpriced items, while
        // true-zero session/map/hourly aggregates render explicit 0ex / 0ex/h.
        var absentCache = Path.Combine(Path.GetTempPath(), $"poe2radar-grind-{Guid.NewGuid():N}.json");
        var book = new PriceBook(absentCache, "Synthetic");
        check(!book.IsLoaded && book.Format(0) == "" && book.Format(double.NaN) == "" && book.TryByName("Unknown") == null,
            "Unpriced/unknown PriceBook values stay unknown instead of rendering as 0ex");
        check(MapGrindTracker.FormatLootValue(book, 0) == "0ex" &&
              MapGrindTracker.FormatLootValue(book, 0, true) == "0ex ?" &&
              MapGrindTracker.FormatExPerHour(book, 0) == "0ex/h",
            "True-zero grind totals and hourly rates display explicit 0ex / 0ex/h");
        check(MapGrindTracker.FormatLootValue(book, 20) == "20ex" &&
              MapGrindTracker.FormatLootValue(book, 20, true) == "20ex ?" &&
              MapGrindTracker.FormatExPerHour(book, 20) == "20ex/h",
            "Positive grind values keep compact PriceBook formatting and thin markers");
        check(MapGrindTracker.FormatLootValue(book, double.NaN) == "" &&
              MapGrindTracker.FormatLootValue(book, -1) == "" &&
              MapGrindTracker.FormatLootValue(book, double.NaN, true) == "" &&
              MapGrindTracker.FormatExPerHour(book, double.NaN) == "" &&
              MapGrindTracker.FormatExPerHour(book, -1) == "",
            "Invalid/non-finite grind values stay empty, never blank /h or invented 0ex");
    }
}
