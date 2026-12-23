#nullable enable
using System.Net;
using System.Runtime.InteropServices;
using System.Net.Http.Json;
using System.Text.Json;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Web;
using NotEnoughExiles2.Overlay.Grind;
using NotEnoughExiles2.Overlay.Pricing;

internal static class MapGrindTests
{
    // Real MemoryReader against a pinned fixture in this test process only.
    private static void CheckBackpack(Action<bool, string> check)
    {
        using var self = NotEnoughExiles2.Core.ProcessHandle.AttachToProcess(Environment.ProcessId);
        var buffer = GC.AllocateArray<byte>(0x20000, pinned: true);
        nint start = Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0), cursor = start;
        nint Block() { cursor += 0x800; return cursor; }
        static void Ptr(nint p, nint value) => Marshal.WriteIntPtr(p, value);
        static void Vector(nint p, nint first, int bytes) =>
            Marshal.StructureToPtr(new StdVector { First = first, Last = first + bytes, End = first + bytes }, p, false);
        nint Text(string value)
        {
            var ptr = Block();
            Marshal.Copy(value.ToCharArray(), 0, ptr, value.Length);
            return ptr;
        }
        nint Details(nint entity, string metadata)
        {
            var details = Block();
            Ptr(entity + Poe2.Entity.EntityDetailsPtr, details);
            Ptr(details + Poe2.EntityDetails.Name, Text(metadata));
            Marshal.WriteIntPtr(details + Poe2.EntityDetails.Name + 2 * IntPtr.Size, metadata.Length);
            return details;
        }

        var live = new Poe2Live(new NotEnoughExiles2.Core.MemoryReader(self), start);
        nint game = Block(), state = Block(), area = Block(), players = Block(), player = Block();
        Ptr(start, game);
        Ptr(game + Poe2.GameState.States, state);
        Ptr(state + Poe2.InGameState.AreaInstanceData, area);
        Vector(area + Poe2.AreaInstance.LocalPlayers, players, IntPtr.Size);
        Ptr(players, player);
        Details(player, "Metadata/Characters/");
        nint server = Block(), data = Block(), record = Block(), inventories = Block(), bag = Block(), slots = Block();
        Ptr(area + Poe2.AreaInstance.ServerDataPtr, server);
        Vector(server + Poe2.ServerData.PlayerServerDataVec, data, IntPtr.Size);
        Ptr(data, record);
        Vector(record + Poe2.ServerData.PlayerInventoriesVec, inventories, 2 * Poe2.ServerData.InvArrayStride);
        Marshal.WriteInt32(inventories + Poe2.ServerData.InvArrayId, 2);
        var main = inventories + Poe2.ServerData.InvArrayStride;
        Marshal.WriteInt32(main + Poe2.ServerData.InvArrayId, 1);
        Ptr(main + Poe2.ServerData.InvArrayPtr, bag);
        Marshal.WriteInt32(bag + Poe2.Inventory.TotalBoxesX, 2);
        Marshal.WriteInt32(bag + Poe2.Inventory.TotalBoxesY, 1);
        Vector(bag + Poe2.Inventory.ItemListVec, slots, 2 * IntPtr.Size);
        check(live.ReadBackpack(area) is { Count: 0 }, "Empty main grid after another inventory is a valid sample");
        nint slot = Block(), item = Block(), lookup = Block(), entries = Block(), list = Block();
        Ptr(slots, slot);
        Ptr(slots + IntPtr.Size, slot);
        Ptr(slot + Poe2.InventoryItem.Item, item);
        Ptr(Details(item, "Metadata/Items/") + Poe2.EntityDetails.ComponentLookUpPtr, lookup);
        Vector(item + Poe2.Entity.ComponentList, list, 2 * IntPtr.Size);
        Vector(lookup + Poe2.ComponentLookUp.NameAndIndexBucket, entries, 2 * Poe2.ComponentLookUp.EntryStride);
        nint Component(int index, string key)
        {
            nint component = Block(), text = Block(), entry = entries + index * Poe2.ComponentLookUp.EntryStride;
            var bytes = System.Text.Encoding.UTF8.GetBytes(key);
            Marshal.Copy(bytes, 0, text, bytes.Length);
            Ptr(entry, text);
            Marshal.WriteInt32(entry + IntPtr.Size, index);
            Ptr(list + index * IntPtr.Size, component);
            return component;
        }
        var row = Block();
        Ptr(Component(0, "Base") + Poe2.BaseComponent.NameRow, row);
        Ptr(row + Poe2.BaseComponent.RowDisplayName, Text("Divine Orb"));
        var stack = Component(1, "Stack");
        Marshal.WriteInt32(stack + Poe2.StackComponent.Count, 3);
        check(live.ReadBackpack(area) is [{ BaseName: "Divine Orb", Stack: 3 }], "Multi-cell item counted once with base and stack");
        Vector(lookup + Poe2.ComponentLookUp.NameAndIndexBucket, entries, Poe2.ComponentLookUp.EntryStride);
        check(live.ReadBackpack(area) == null, "Truncated lookup cannot turn a missing Stack entry into a single item");
        Vector(lookup + Poe2.ComponentLookUp.NameAndIndexBucket, entries, 2 * Poe2.ComponentLookUp.EntryStride);
        Marshal.WriteInt32(stack + Poe2.StackComponent.Count, 0);
        check(live.ReadBackpack(area) == null, "Broken stack fails the entire grid");
        Marshal.WriteInt32(stack + Poe2.StackComponent.Count, 3);
        Ptr(slots + IntPtr.Size, Block());
        check(live.ReadBackpack(area) == null, "One unresolved occupied cell rejects all items");
        Ptr(slots + IntPtr.Size, 0);
        Ptr(state + Poe2.InGameState.AreaInstanceData, 0);
        check(live.ReadBackpack(area) == null, "A detached area invalidates a complete read");
        Ptr(state + Poe2.InGameState.AreaInstanceData, area);
        Marshal.WriteInt32(bag + Poe2.Inventory.TotalBoxesX, 3);
        check(live.ReadBackpack(area) == null, "Mismatched vector length fails closed");
        GC.KeepAlive(buffer);
    }

    private static void CheckFarm(Action<bool, string> check)
    {
        static Poe2Live.ItemDetails Item(int count, int address = 1, string name = "Divine Orb", string? art = null) =>
            new(address, art == null ? Poe2Live.Rarity.Normal : Poe2Live.Rarity.Unique, true, "", name, 0, [], art, count);
        static Poe2Live.EntityDot Mob(uint id, int hp = 10, Poe2Live.Rarity rarity = Poe2Live.Rarity.Normal) =>
            new(id, 0, default, default, Poe2Live.EntityCategory.Monster, "Synthetic", hp, 10, false, 0, rarity, false);

        var directory = Directory.CreateTempSubdirectory("grind-");
        try
        {
            var path = Path.Combine(directory.FullName, "history.json");
            var tracker = new MapGrindTracker(path);
            long now = 0, revision = 1;
            PriceResult? Price(GroundItemObservation item) => item switch
            {
                { Rarity: Poe2Live.Rarity.Unique, Art: "A" } => new("Synthetic unique", 7, 10, "UniqueWeapons"),
                { Name: "Divine Orb" } => new("Divine Orb", revision * 100, 10, "Currency"),
                { Name: "Unknown" } when revision == 3 => new("Unknown", 2, 1, "Other"),
                _ => null
            };
            void Tick(Poe2Live.ItemDetails[]? bag, uint hash = 1, string code = "MapRavine",
                List<Poe2Live.EntityDot>? mobs = null, bool enabled = true) =>
                tracker.Update(hash, code, null, 65, [], now += 1000, enabled, Price, _ => 999,
                    priceRevision: revision, entities: mobs, bag: bag, bagRead: true);
            GrindSnapshot Snap() => tracker.Snapshot(now);
            FarmTotals Farm() => Snap().ActiveMap!.Farm;
            check(!File.Exists(path) && Snap().History.Count == 0, "Missing history starts empty without a write");
            Tick(null);
            Tick([Item(0)]);
            check(!Farm().Sampled && !Snap().ActiveMap!.BagReady, "Failed and invalid reads cannot start a baseline");
            Tick([Item(5)]);
            Tick([Item(2), Item(3, 2)]);
            Tick([Item(5, 3)]);
            Tick([]);
            Tick([Item(5)]);
            check(Farm() is { Sampled: true, CollectedEx: 0 }, "Mid-map baseline, split, merge, address change and brief cursor removal are neutral");
            Tick([Item(7)]);
            Tick(null);
            Tick([Item(7)]);
            check(Farm().CollectedEx == 0 && Snap().ActiveMap!.BagReady, "Failed sample breaks confirmation until reads recover");
            Tick([Item(7), Item(3, 2, "Unknown")]);
            check(Farm().CollectedEx == 200 && Farm().Unpriced == 0, "A stable gain confirms independently of other pickups and ground floors");
            Tick([Item(7), Item(3, 2, "Unknown"), Item(1, 3, "Base", "A")]);
            Tick([Item(7), Item(3, 2, "Unknown"), Item(1, 3, "Base", "A") with { Identified = false }]);
            check(Farm() is { CollectedEx: 207, Unpriced: 3 }, "Unique art and base survive identification, unpriced units stay explicit");
            Tick(null);
            Tick([Item(4), Item(-1, 2)]);
            Tick([Item(4), Item(-1, 2)]);
            check(Farm().CollectedEx == 207 && !Snap().ActiveMap!.BagReady, "Repeated partial/invalid samples cannot count as losses");
            Tick([Item(4)]);
            Tick([Item(4)]);
            check(Farm() is { CollectedEx: -100, Unpriced: 0 }, "Stable removals subtract even below the entry baseline");
            Tick([Item(7), Item(3, 2, "Unknown")]);
            Tick([Item(7), Item(3, 2, "Unknown")]);
            check(Farm() is { CollectedEx: 200, Unpriced: 3 }, "Dropping and picking back up counts net once");
            Tick([Item(100)]);
            tracker.Pause(now);
            Tick([Item(100)]);
            Tick([Item(100)]);
            Tick([], 0, "");
            Tick([]);
            Tick([]);
            Tick([Item(90)], enabled: false);
            Tick([Item(90)]);
            Tick([Item(90)]);
            check(Farm() is { CollectedEx: 200, Unpriced: 3 }, "Loading, missing area and disabled gaps discard pending changes and rebaseline");

            var live = new List<Poe2Live.EntityDot>
            {
                Mob(1), Mob(2, rarity: Poe2Live.Rarity.Magic), Mob(3, rarity: Poe2Live.Rarity.Rare),
                Mob(4, rarity: Poe2Live.Rarity.Unique), Mob(5, 0), Mob(6) with { Reaction = 1 },
                Mob(7) with { Category = Poe2Live.EntityCategory.Npc }, Mob(8) with { Metadata = "SyntheticDaemon" },
                Mob(9) with { Metadata = "Invisible" }, Mob(10) with { Metadata = "MonsterMods" },
                Mob(11) with { HpMax = 0 }, Mob(12)
            };
            var dead = live.Select(e => e with { HpCur = 0, HpMax = e.Id == 12 ? 0 : 10 }).ToList();
            Tick(null, mobs: live);
            Tick(null, mobs: dead);
            Tick(null, mobs: live);
            Tick(null, mobs: dead);
            check(Farm().Kills == new GrindKills(1, 1, 1, 1), "Only hostile observed deaths with valid life count once across phases, excluding corpses, junk, NPCs and friendly entities");
            check(!File.Exists(path), "World ticks do not write history");
            Tick([], 2, "G1_town");
            var saved = new MapGrindTracker(path).Snapshot(0);
            check(saved.History is [{ Hash: 1, Farm.CollectedEx: 200, Farm.Unpriced: 3, Farm.Kills.Total: 4 }] &&
                !File.ReadAllText(path).Contains("Divine Orb"), "Leave persists summary only, with unpriced and rarity counts");
            revision = 2;
            Tick([Item(40)], 2, "G1_town");
            check(Snap().HistoryStats.CollectedEx == 400 && Snap().Session.CollectedEx == 400, "Town price revision updates left map and saved summary in memory");
            revision = 3;
            Tick([], 3, "HideoutShoreline");
            Tick([Item(1)], mobs: dead);
            Tick([Item(2)]);
            Tick([Item(2)]);
            check(Farm() is { CollectedEx: 906, Unpriced: 0, Kills.Total: 4 } && Snap().ActiveMap!.Visits == 2,
                "Town and hideout changes are excluded, previously unknown prices resolve, a fresh visit adds only its own gain");
            var cfg = JsonSerializer.Deserialize<GrindSettings>("""{"enabled":true}""", JsonSerializerOptions.Web)!;
            check(cfg.Enabled && cfg.ShowHud && cfg.Unit == "Auto" && cfg.Position == "BottomLeft" && cfg.Fields.Contains("time"),
                "Old settings preserve HUD and default anchor");
            cfg.Position = "AboveExperience";
            cfg.Fields = ["collected", "session", "rate", "normal", "magic", "rare", "unique"];
            cfg.Currencies = ["divine orb", "Divine Orb", "Chaos Orb", "Exalted Orb", "Fourth"];
            var summary = tracker.LiveSummary(now, cfg.Currencies);
            var cache = Path.Combine(directory.FullName, "prices.json");
            File.WriteAllText(cache, """
                {"Version":3,"League":"Synthetic","ExPerDivine":300,"ExPerChaos":0.5,"ByName":{"Divine Orb":{"Name":"Divine Orb","Exalted":300,"Quantity":10,"Category":"Currency"}}}
                """);
            var book = new PriceBook(cache, "Synthetic");
            foreach (var (unit, text) in new[] { ("Auto", "3.02div"), ("Divine", "3.02div"), ("Exalted", "906ex"), ("Chaos", "1812c") })
            {
                cfg.Unit = unit;
                var hud = MapGrindTracker.BuildHud(summary, book, cfg);
                var fields = string.Join(" ", hud.Lines);
                check(hud.Centered && fields.Contains("Bag " + text) && fields.Contains("Session " + text) && fields.Contains("/h") &&
                    fields.Contains("divine orb 3") && summary.CurrencyCounts.Length == 3 && !fields.Contains("Fourth") &&
                    !fields.Contains("Ground") && !fields.Contains("Ravine") && fields.Contains("N 1") && fields.Contains("U 1"),
                    $"HUD {unit}, chosen fields, centered anchor and three case-insensitive map currency counts");
            }
            Tick([], 4, "MapOasis", [Mob(1)]);
            Tick([Item(1)], 4, "MapOasis", [Mob(1, 0)]);
            Tick([Item(1)], 4, "MapOasis");
            tracker.SaveHistory();
            var stats = Snap();
            check(stats.Session is { Maps: 2, CollectedEx: 1206, PerMap: 603, Kills: 5, BestName: "Ravine" } &&
                  stats.HistoryStats is { Maps: 2, CollectedEx: 1206, PerMap: 603, Kills: 5, BestEx: 906 } &&
                  Math.Abs(stats.Session.PerHour - 1206 * 3_600_000d / stats.OverallMs) < .001 &&
                  Math.Abs(stats.HistoryStats.PerHour - 1206 * 3_600_000d / stats.MapMs) < .001,
                "Session includes town time, history uses map time, resumed row updates once, kills are map-local");
            tracker = new MapGrindTracker(path);
            Tick([]);
            tracker.Reset();
            check(new MapGrindTracker(path).Snapshot(0).History.Count(r => r.Hash == 1) == 2,
                "Reset saves active map and repeated hash after restart keeps distinct starts");
            check(tracker.ClearHistory() && new MapGrindTracker(path).Snapshot(0).History.Count == 0,
                "Explicit clear persists separately from session reset");
            var row = stats.History[0];
            File.WriteAllText(path, JsonSerializer.Serialize(Enumerable.Range(1, 501).Select(i => row with { Hash = (uint)i })));
            tracker = new MapGrindTracker(path);
            Tick([], 999);
            tracker.SaveHistory();
            var bounded = new MapGrindTracker(path).Snapshot(0).History;
            check(bounded.Count == 500 && bounded[0].Hash == 999 && bounded[^1].Hash == 499 &&
                directory.GetFiles("*.tmp").Length == 0, "Newest 500 retained across load, insert and atomic replacement");
            File.WriteAllText(path, "[{");
            tracker = new MapGrindTracker(path);
            check(Snap().History.Count == 0 && File.ReadAllText(directory.GetFiles("*.corrupt").Single().FullName) == "[{",
                "Damaged file preserved and ignored");
            Tick([]);
            tracker.SaveHistory();
            check(new MapGrindTracker(path).Snapshot(0).History.Count == 1, "Fresh history works after corruption");
        }
        finally { directory.Delete(true); }

        var clears = 0;
        using var api = new ApiServer(() => null!, new RadarSettings(), () => [], _ => { }, () => { },
            null!, null!, null!, () => [], () => [], clearGrindHistory: () => { clears++; return true; });
        api.Start();
        using var client = new HttpClient();
        var url = api.Address + "api/grind";
        using var blocked = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(new { action = "clearHistory" }) };
        blocked.Headers.Add("Origin", "https://example.com");
        using var forbidden = client.Send(blocked);
        using var invalid = client.PostAsJsonAsync(url, new { action = "other" }).GetAwaiter().GetResult();
        check(forbidden.StatusCode == HttpStatusCode.Forbidden && invalid.StatusCode == HttpStatusCode.BadRequest && clears == 0,
            "Untrusted and malformed actions cannot erase history");
        using var ok = client.PostAsJsonAsync(url, new { action = "clearHistory" }).GetAwaiter().GetResult();
        check(ok.IsSuccessStatusCode && clears == 1, "Trusted history clear invokes only its own action once");
    }

    public static void Run(Action<bool, string> check)
    {
        CheckBackpack(check);
        CheckFarm(check);
        // Repo world-area classification: only Map* endgame codes are map rows; towns/hideouts/campaign excluded.
        check(MapGrindTracker.ClassifyArea("MapRavine") == GrindAreaKind.Map, "Map* is a real map");
        check(MapGrindTracker.ClassifyArea("RitualLeagueBoss") == GrindAreaKind.Map, "A Crux run counts as a map");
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
        var defaultSettings = new NotEnoughExiles2.Overlay.Config.GrindSettings();
        check(!defaultSettings.Enabled && defaultSettings.ShowHud, "Grind tracker is off by default with optional HUD enabled when tracker is on");

        var prices = new Dictionary<string, (double ex, string category, int qty)>
        {
            ["Divine Orb"] = (100, "Currency", 100),
            ["Unique"] = (4, "UniqueWeapons", 100),
            ["Thin"] = (10, "Currency", 1),
            ["Zero"] = (0, "Currency", 100),
            ["Neg"] = (-5, "Currency", 100),
            ["NaN"] = (double.NaN, "Currency", 100),
            ["Inf"] = (double.PositiveInfinity, "Currency", 100),
        };
        var quotes = 0;
        PriceResult? Price(GroundItemObservation o)
        {
            quotes++;
            if (o.Name is { Length: > 0 } name && prices.TryGetValue(name, out var p))
                return new PriceResult(name, p.ex, p.qty, p.category);
            return null;
        }
        var uniqueFloor = 5.0;
        var currencyFloor = 1.0;
        var otherFloor = 1.0;
        double Floor(string group) => group switch
        {
            "Uniques" => uniqueFloor,
            "Currency" => currencyFloor,
            _ => otherFloor,
        };
        var minQty = 2;
        long revision = 1;
        GroundItemObservation Obs(uint id, string? name, int stack = 1,
            Poe2Live.Rarity rarity = Poe2Live.Rarity.Normal, string? art = null) =>
            new(id, name, art, true, rarity, stack);

        // ── Visit states, coherent time/top rows, duplicate-safe returns, incremental quote budget ──
        var tracker = new MapGrindTracker();
        tracker.Update(1, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 0, true, Price, Floor, minQty, revision);
        check(quotes == 1, "New observation quotes once");
        var snap = tracker.Snapshot(0);
        check(snap.ActiveMap is { Code: "MapRavine", Name: "Ravine", Level: 65, DurationMs: 0, ItemCount: 1, ValueExalted: 100, Active: true, Resumed: false, Visits: 1, State: "active" },
            "Initial map row records name/code/level, price, active state and zero timer");
        check(snap.VisitedMaps == 1 && snap.LastMap is null && snap.BestMap?.Hash == 1,
            "A visited map is counted once without claiming completion; no last-left map yet");

        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb"), Obs(2, "Unknown", 3), Obs(1, "Divine Orb")], 10_000, true, Price, Floor, minQty, revision);
        check(quotes == 2, "Duplicate/unchanged entity id is not re-quoted; only the new unknown id quotes");
        snap = tracker.Snapshot(10_000);
        check(snap.ActiveMap is { DurationMs: 10_000, ItemCount: 1, ValueExalted: 100 },
            "Duplicate entity id counts once and unpriced item is excluded");
        check(snap.OverallMs == 10_000 && snap.MapMs == 10_000 && snap.TownHideoutMs == 0 &&
              Math.Abs(snap.ExPerHourMap - 36_000) < 0.01 && snap.OverallMs == snap.MapMs + snap.TownHideoutMs + snap.OtherMs,
            "Live map timer, Ex/h in-map and time buckets use the in-progress duration coherently");

        tracker.Update(1, "MapRavine", null, 65, [Obs(1, "Divine Orb"), Obs(2, "Unknown", 3)], 20_000, true, Price, Floor, minQty, revision);
        check(quotes == 2, "Unchanged repeat world tick makes zero quote calls");

        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
             Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf")], 30_000, true, Price, Floor, minQty, revision);
        check(quotes == 7, "Changed stack reuses the unit quote; only new entries quote (5 new ids)");
        snap = tracker.Snapshot(30_000);
        check(snap.ActiveMap is { ItemCount: 2, ValueExalted: 310 } &&
              snap.ActiveMap.TopDrops[0] is { Name: "Divine Orb", Stack: 3, Exalted: 300 } &&
              snap.ActiveMap.TopDrops[1] is { Name: "Thin", Thin: true },
            "Stack change updates the same entity-id total once; zero/negative/non-finite prices stay unknown and thin flag is set");

        // Price data appears (late availability) but the PriceBook revision has not changed yet: no quote.
        prices["Unknown"] = (12.5, "Currency", 100);
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
             Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf")], 35_000, true, Price, Floor, minQty, revision);
        check(quotes == 7 && tracker.Snapshot(35_000).ActiveMap is { ItemCount: 2, ValueExalted: 310 },
            "Late price availability waits for a price revision instead of per-tick re-pricing");

        revision = 2;
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
             Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf"), Obs(8, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            40_000, true, Price, Floor, minQty, revision);
        check(quotes == 15, "Price revision + one new entry re-quotes only the 7 stored entries once plus the new unique");
        snap = tracker.Snapshot(40_000);
        check(snap.ActiveMap is { ItemCount: 3 } && Math.Abs(snap.ActiveMap.ValueExalted - 347.5) < 0.001 &&
              snap.ActiveMap.TopDrops[2] is { Name: "Thin", Thin: true } &&
              snap.ActiveMap.TopDrops.Count == 3,
            "Late-resolved price updates the stored entry; unique below its floor stays excluded");

        // Relevant floor change while in the map re-quotes stored entries once (no revision bump).
        uniqueFloor = 3.0;
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
             Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf"), Obs(8, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            45_000, true, Price, Floor, minQty, revision);
        check(quotes == 23, "Unique floor change refreshes all 8 stored entries exactly once");
        snap = tracker.Snapshot(45_000);
        check(snap.ActiveMap is { ItemCount: 4 } && Math.Abs(snap.ActiveMap.ValueExalted - 351.5) < 0.001,
            "Lowered floor now includes the unique; zero/negative/non-finite entries remain excluded");

        // MinQuantity change (confidence/thin marker) refreshes once; next unchanged tick is free.
        minQty = 1;
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
             Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf"), Obs(8, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            50_000, true, Price, Floor, minQty, revision);
        check(quotes == 31, "MinQuantity change re-quotes the 8 stored entries once");
        snap = tracker.Snapshot(50_000);
        check(snap.ActiveMap is { ItemCount: 4 } && Math.Abs(snap.ActiveMap.ValueExalted - 351.5) < 0.001 &&
              snap.ActiveMap.TopDrops.All(d => !d.Thin),
            "MinQuantity change clears thin markers without changing totals");
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 3), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
             Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf"), Obs(8, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            52_000, true, Price, Floor, minQty, revision);
        check(quotes == 31, "Unchanged tick after settings refresh makes no quote calls");

        // Stack change again: total updates immediately, still no quote.
        tracker.Update(1, "MapRavine", null, 65,
            [Obs(1, "Divine Orb", 2), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
             Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf"), Obs(8, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt")],
            55_000, true, Price, Floor, minQty, revision);
        snap = tracker.Snapshot(55_000);
        check(quotes == 31 && snap.ActiveMap is { ItemCount: 4 } && Math.Abs(snap.ActiveMap.ValueExalted - 251.5) < 0.001 &&
              snap.ActiveMap.TopDrops[0] is { Name: "Divine Orb", Stack: 2, Exalted: 200 },
            "Stack reduction updates total without re-quoting");

        // Leaving the map only marks it left; no completion and no drop loss.
        var sameItems = new[]
        {
            Obs(1, "Divine Orb", 2), Obs(2, "Unknown", 3), Obs(3, "Thin"), Obs(4, "Zero"),
            Obs(5, "Neg"), Obs(6, "NaN"), Obs(7, "Inf"), Obs(8, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt"),
        };
        tracker.Update(2, "G1_town", null, 15, [], 65_000, true, Price, Floor, minQty, revision);
        snap = tracker.Snapshot(65_000);
        check(snap.ActiveMap is null && snap.VisitedMaps == 1 && snap.Maps.Count == 1 &&
              snap.Maps[0] is { Code: "MapRavine", DurationMs: 65_000, Active: false, Resumed: false, Visits: 1, State: "left", ItemCount: 4 } &&
              Math.Abs(snap.Maps[0].ValueExalted - 251.5) < 0.001 &&
              snap.LastMap?.Hash == 1 && snap.BestMap?.Hash == 1 &&
              snap.OverallMs == snap.MapMs && snap.TownHideoutMs == 0 && snap.OtherMs == 0,
            "Leaving a map marks it left (not completed); last/best/top rows stay coherent");
        check(quotes == 31, "Leaving a map does not re-quote stored drops");

        tracker.Update(2, "G1_town", null, 15, [], 75_000, true, Price, Floor, minQty, revision);
        snap = tracker.Snapshot(75_000);
        check(quotes == 31 && snap.ActiveMap is null && snap.VisitedMaps == 1 &&
              snap.MapMs == 65_000 && snap.TownHideoutMs == 10_000 && snap.OverallMs == 75_000 &&
              snap.OverallMs == snap.MapMs + snap.TownHideoutMs + snap.OtherMs && snap.Maps[0].DurationMs == 65_000,
            "Repeated town ticks accumulate town/overall time only, keeping buckets coherent");

        // Return to the same map hash: same row resumes, no duplicate visited count, no re-quote.
        tracker.Update(1, "MapRavine", null, 65, sameItems, 85_000, true, Price, Floor, minQty, revision);
        snap = tracker.Snapshot(85_000);
        check(quotes == 31 && snap.ActiveMap is { Hash: 1, Active: true, Resumed: true, Visits: 2, State: "active", DurationMs: 65_000, ItemCount: 4 } &&
              Math.Abs(snap.ActiveMap.ValueExalted - 251.5) < 0.001 &&
              snap.VisitedMaps == 1 && snap.Maps.Count == 1 &&
              snap.MapMs == 65_000 && snap.TownHideoutMs == 20_000 && snap.OverallMs == 85_000 &&
              snap.OverallMs == snap.MapMs + snap.TownHideoutMs + snap.OtherMs,
            "Same-map return resumes the same row, marks resumed, keeps unique visited count and full coherent buckets");
        tracker.Update(1, "MapRavine", null, 65, sameItems, 95_000, true, Price, Floor, minQty, revision);
        snap = tracker.Snapshot(95_000);
        check(quotes == 31 && snap.ActiveMap is { DurationMs: 75_000 } &&
              Math.Abs(snap.ExPerHourMap - 251.5 * 3_600_000.0 / 75_000) < 0.01 &&
              Math.Abs(snap.ExPerHourOverall - 251.5 * 3_600_000.0 / 95_000) < 0.01,
            "Returned map resumes timing and hourly rates without re-pricing");
        var row1 = snap.Maps.Single();
        check(snap.BestMap == row1 && snap.LastMap == row1 &&
              Math.Abs(snap.TotalLootExalted - snap.Maps.Sum(r => r.ValueExalted)) < 0.001 &&
              Math.Abs(snap.TopDrops.Sum(d => d.Exalted) - 251.5) < 0.001 &&
              snap.TopDrops[0] is { Name: "Divine Orb", Exalted: 200 },
            "Best/last/total/top drops stay coherent with the live active row");

        // Second map, then return to the first: unique rows, last-left order and resumed state stay coherent.
        tracker.Update(3, "MapOasis", null, 70, [Obs(1, "Divine Orb")], 105_000, true, Price, Floor, minQty, revision);
        check(quotes == 32, "New map's new drop quotes once (same entity id in another map is a separate entry)");
        snap = tracker.Snapshot(105_000);
        check(snap.VisitedMaps == 2 && snap.Maps.Count == 2 &&
              snap.Maps[0] is { Hash: 1, Active: false, Resumed: true, Visits: 2, State: "resumed", DurationMs: 85_000 } &&
              snap.ActiveMap is { Hash: 3, Code: "MapOasis", Active: true, Resumed: false, Visits: 1, DurationMs: 0, ItemCount: 1 } &&
              snap.LastMap?.Hash == 1 && snap.BestMap?.Hash == 1 &&
              snap.OverallMs == 105_000 && snap.MapMs == 85_000 && snap.TownHideoutMs == 20_000 &&
              snap.OverallMs == snap.MapMs + snap.TownHideoutMs + snap.OtherMs,
            "Second map adds one unique row; left-and-returned first map reads resumed; buckets and best/last coherent");
        tracker.Update(1, "MapRavine", null, 65, sameItems, 115_000, true, Price, Floor, minQty, revision);
        snap = tracker.Snapshot(115_000);
        check(quotes == 32 && snap.VisitedMaps == 2 && snap.Maps.Count == 2 &&
              snap.ActiveMap is { Hash: 1, Active: true, Resumed: true, Visits: 3, DurationMs: 85_000 } &&
              snap.Maps.First(m => m.Hash == 3) is { Active: false, Resumed: false, Visits: 1, State: "left", DurationMs: 10_000 } &&
              snap.LastMap?.Hash == 3 && snap.BestMap?.Hash == 1 &&
              snap.OverallMs == 115_000 && snap.MapMs == 95_000 && snap.TownHideoutMs == 20_000,
            "Third visit to first map still one row (visits=3), no duplicate visited count or re-quote; last map is latest left");
        tracker.Update(4, "G1_town", null, 15, [], 125_000, true, Price, Floor, minQty, revision);
        snap = tracker.Snapshot(125_000);
        check(quotes == 32 && snap.VisitedMaps == 2 && snap.Maps.Count == 2 &&
              snap.Maps.First(m => m.Hash == 1) is { Active: false, Resumed: true, Visits: 3, State: "resumed", DurationMs: 95_000 } &&
              snap.LastMap?.Hash == 1 && snap.BestMap?.Hash == 1 &&
              Math.Abs(snap.TotalLootExalted - (251.5 + 100)) < 0.001 &&
              snap.OverallMs == snap.MapMs + snap.TownHideoutMs + snap.OtherMs,
            "Leaving a resumed map marks it resumed (not completed) with unique rows and coherent total buckets");

        // ── Global settings/price refresh while between maps (stored rows update) ──
        var townPrices = new Dictionary<string, (double ex, string category)>
        {
            ["Divine Orb"] = (100, "Currency"),
            ["Unique"] = (4, "UniqueWeapons"),
        };
        var townQuotes = 0;
        var townUniqueFloor = 5.0;
        PriceResult? TownPrice(GroundItemObservation o)
        {
            townQuotes++;
            return o.Name is { Length: > 0 } name && townPrices.TryGetValue(name, out var p)
                ? new PriceResult(name, p.ex, 100, p.category) : null;
        }
        double TownFloor(string group) => group == "Uniques" ? townUniqueFloor : 1.0;
        var townTracker = new MapGrindTracker();
        var townItems = new[] { Obs(1, "Divine Orb"), Obs(2, "Unique", 1, Poe2Live.Rarity.Unique, "UniqueArt") };
        townTracker.Update(10, "MapRavine", null, 65, townItems, 0, true, TownPrice, TownFloor, 2, 1);
        check(townQuotes == 2 && townTracker.Snapshot(0).ActiveMap is { ItemCount: 1, ValueExalted: 100 },
            "Town refresh fixture starts with two entries and unique below floor excluded");
        townTracker.Update(11, "G1_town", null, 15, [], 10_000, true, TownPrice, TownFloor, 2, 1);
        check(townQuotes == 2, "Leaving map makes no quote calls");
        townPrices["Divine Orb"] = (200, "Currency");
        townTracker.Update(11, "G1_town", null, 15, [], 20_000, true, TownPrice, TownFloor, 2, 2);
        check(townQuotes == 4,
            "Price revision in town refreshes both stored entries once");
        snap = townTracker.Snapshot(20_000);
        check(snap.Maps.Single() is { ValueExalted: 200, DurationMs: 10_000, State: "left" },
            "Stored map row updates on price revision while outside the map");
        townUniqueFloor = 3.0;
        townTracker.Update(11, "G1_town", null, 15, [], 30_000, true, TownPrice, TownFloor, 2, 2);
        check(townQuotes == 6, "Floor change in town refreshes both stored entries once");
        snap = townTracker.Snapshot(30_000);
        check(snap.Maps.Single() is { ValueExalted: 204, ItemCount: 2 },
            "Stored map row includes newly unfloored unique after town refresh");
        townTracker.Update(11, "G1_town", null, 15, [], 35_000, true, TownPrice, TownFloor, 2, 2);
        check(townQuotes == 6, "Unchanged town ticks make zero quote calls");
        townTracker.Update(10, "MapRavine", null, 65, townItems, 40_000, true, TownPrice, TownFloor, 2, 2);
        snap = townTracker.Snapshot(40_000);
        check(townQuotes == 6 && snap.ActiveMap is { Hash: 10, ValueExalted: 204, Resumed: true, Visits: 2, DurationMs: 10_000 },
            "Returning to refreshed map reuses stored entries and resumes without re-quoting");

        // ── Zero-drop maps and campaign time buckets ──
        var zero = new MapGrindTracker();
        zero.Update(10, "MapRavine", null, 65, [], 1_000, true, Price, Floor, minQty, revision);
        zero.Update(11, "MapOasis", null, 65, [], 11_000, true, Price, Floor, minQty, revision);
        var zs = zero.Snapshot(11_000);
        check(zs.VisitedMaps == 2 && zs.Maps.Count == 2 &&
              zs.Maps[0] is { Code: "MapRavine", DurationMs: 10_000, ItemCount: 0, ValueExalted: 0, Active: false, State: "left" } &&
              zs.Maps[1] is { Code: "MapOasis", Active: true, ItemCount: 0, ValueExalted: 0 } &&
              zs.LastMap?.Hash == 10,
            "Zero-drop map finalizes as left on hash change and leaves a zero-value row");
        zero.Update(12, "G1_2", null, 5, [], 21_000, true, Price, Floor, minQty, revision);
        zs = zero.Snapshot(21_000);
        check(zs.VisitedMaps == 2 && zs.Maps.Count == 2 && zs.TotalLootExalted == 0 &&
              zs.Maps[1] is { Active: false, DurationMs: 10_000, State: "left" } && zs.LastMap?.Hash == 11 &&
              zs.OverallMs == zs.MapMs + zs.TownHideoutMs + zs.OtherMs,
            "Second zero-drop map records as left too; campaign switch adds no map row");
        zero.Update(12, "G1_2", null, 5, [], 26_000, true, Price, Floor, minQty, revision);
        zs = zero.Snapshot(26_000);
        check(zs.OtherMs == 5_000 && zs.MapMs == 20_000 && zs.OverallMs == 25_000 &&
              zs.OverallMs == zs.MapMs + zs.TownHideoutMs + zs.OtherMs,
            "Campaign time is tracked separately from map time");

        // ── Reset mid-map clears the session and restarts the same map fresh ──
        var reset = new MapGrindTracker();
        var resetQuotes = 0;
        PriceResult? ResetPrice(GroundItemObservation o)
        {
            resetQuotes++;
            return new PriceResult("Divine Orb", 100, 100, "Currency");
        }
        reset.Update(20, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 1_000, true, ResetPrice, Floor, 2, 1);
        reset.Update(20, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 11_000, true, ResetPrice, Floor, 2, 1);
        check(resetQuotes == 1 && reset.Snapshot(11_000).ActiveMap is { DurationMs: 10_000, ValueExalted: 100 },
            "Mid-map state exists before reset");
        reset.Reset();
        var cleared = reset.Snapshot(20_000);
        check(cleared.OverallMs == 0 && cleared.VisitedMaps == 0 && cleared.ActiveMap is null &&
              cleared.Maps.Count == 0 && cleared.TotalLootExalted == 0 && cleared.TopDrops.Count == 0,
            "Reset clears active map, rows, visited count, totals and live timer");
        reset.Update(20, "MapRavine", null, 65, [], 21_000, true, ResetPrice, Floor, 2, 1);
        var fresh = reset.Snapshot(21_000);
        check(fresh.ActiveMap is { DurationMs: 0, ItemCount: 0, ValueExalted: 0, Active: true, Resumed: false, Visits: 1 } &&
              fresh.VisitedMaps == 1 && fresh.Maps.Count == 1 && resetQuotes == 1,
            "Same map restarts fresh at zero after a mid-map reset without stale drops");
        reset.Update(20, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 31_000, true, ResetPrice, Floor, 2, 1);
        check(resetQuotes == 2, "Post-reset observation quotes once as a new entry");
        reset.Update(21, "G1_town", null, 15, [], 36_000, true, ResetPrice, Floor, 2, 1);
        var ended = reset.Snapshot(36_000);
        check(ended.VisitedMaps == 1 && ended.Maps.Count == 1 &&
              ended.Maps[0] is { DurationMs: 15_000, ItemCount: 1, ValueExalted: 100, Active: false, State: "left" } &&
              ended.LastMap?.Hash == 20 && Math.Abs(ended.TotalLootExalted - 100) < 0.001,
            "Post-reset map marks left normally with no old drops");

        // ── Disabled/pause keeps idle gaps out of live time and summaries ──
        var pause = new MapGrindTracker();
        var pauseQuotes = 0;
        PriceResult? PausePrice(GroundItemObservation o) { pauseQuotes++; return new PriceResult("Divine Orb", 100, 100, "Currency"); }
        pause.Update(30, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 1_000, true, PausePrice, Floor, 2, 1);
        pause.Update(30, "MapRavine", null, 65, null, 11_000, false, PausePrice, Floor, 2, 1);
        check(pause.Snapshot(20_000).ActiveMap is { DurationMs: 10_000 } &&
              pause.LiveSummary(20_000) is { ActiveMapDurationMs: 10_000, HasActiveMap: true },
            "Disabling pauses accumulation and stops the live timer");
        pause.Update(30, "MapRavine", null, 65, null, 30_000, true, PausePrice, Floor, 2, 1);
        pause.Update(30, "MapRavine", null, 65, null, 40_000, true, PausePrice, Floor, 2, 1);
        check(pause.Snapshot(40_000).ActiveMap is { DurationMs: 20_000 } &&
              pause.LiveSummary(40_000) is { ActiveMapDurationMs: 20_000 } &&
              pauseQuotes == 1,
            "Re-enabling resumes from the new tick without counting the disabled gap or re-quoting");

        // ── Offline HUD summary, visibility gate and labels (no live reads/rendering) ──
        var hudLive = tracker.LiveSummary(125_000);
        check(hudLive is { HasActiveMap: false, SessionValueExalted: > 351.4 },
            "Live summary outside maps reports session total and no active map");
        var hudTracker = new MapGrindTracker();
        hudTracker.Update(50, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 0, true, Price, Floor, 2, 1);
        var hudLive2 = hudTracker.LiveSummary(10_000);
        var absentCache = Path.Combine(Path.GetTempPath(), $"notenoughexiles2-grind-{Guid.NewGuid():N}.json");
        var book = new PriceBook(absentCache, "Synthetic");
        var hud = MapGrindTracker.BuildHud(hudLive2, book, defaultSettings);
        var hudText = string.Join(" ", hud.Lines);
        check(hud.HasActiveMap && !hud.Centered && hudText.Contains("0:10 Ravine") &&
              hudText.Contains("Ground seen 100ex") && hudText.Contains("Waiting for bag"),
            "Legacy HUD position, map time, ground seen and unavailable bag stay distinct");
        var zeroHudTracker = new MapGrindTracker();
        zeroHudTracker.Update(51, "MapRavine", null, 65, [], 0, true, Price, Floor, 2, 1);
        var zeroHud = MapGrindTracker.BuildHud(zeroHudTracker.LiveSummary(10_000), book, defaultSettings);
        check(string.Join(" ", zeroHud.Lines).Contains("Ground seen 0ex"), "True-zero ground value is explicit");
        check(MapGrindTracker.FormatDuration(0) == "0:00" && MapGrindTracker.FormatDuration(65_000) == "1:05" &&
              MapGrindTracker.FormatDuration(3_661_000) == "1:01:01",
            "HUD duration format is compact m:ss / h:mm:ss");
        check(MapGrindTracker.DescribeState(true, false) == "active" &&
              MapGrindTracker.DescribeState(false, false) == "left" &&
              MapGrindTracker.DescribeState(false, true) == "resumed" &&
              MapGrindTracker.DescribeState(true, true) == "active",
            "Map states distinguish active, left and resumed");
        check(MapGrindTracker.GroundLootSeenLabel == "Priced ground loot seen",
            "Shared total label is priced ground loot seen");

        check(MapGrindTracker.HudVisible(true, true, true, false, GamePanelKind.None, true),
            "HUD is visible only with tracker/HUD enabled, in game, in an active map and no panels");
        check(!MapGrindTracker.HudVisible(false, true, true, false, GamePanelKind.None, true) &&
              !MapGrindTracker.HudVisible(true, false, true, false, GamePanelKind.None, true) &&
              !MapGrindTracker.HudVisible(true, true, false, false, GamePanelKind.None, true) &&
              !MapGrindTracker.HudVisible(true, true, true, true, GamePanelKind.None, true) &&
              !MapGrindTracker.HudVisible(true, true, true, false, GamePanelKind.None, false),
            "HUD hides when disabled, HUD off, not in game, Atlas open or no active map");
        foreach (var panel in new[]
                 {
                     GamePanelKind.Inventory, GamePanelKind.Stash, GamePanelKind.Vendor,
                     GamePanelKind.RitualRewards, GamePanelKind.Runeforge,
                     GamePanelKind.CurrencyExchange, GamePanelKind.Atlas,
                 })
            check(!MapGrindTracker.HudVisible(true, true, true, false, panel, true),
                $"HUD hides behind {panel} panel");

        // ── Offline formatting fixture: 0 vs unknown/invalid ──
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

        // ── Thread-safe snapshot/reset/live-summary smoke (no live game/API/UI) ──
        var threaded = new MapGrindTracker();
        threaded.Update(40, "MapRavine", null, 65, [Obs(1, "Divine Orb")], 0, true, Price, Floor, 2, 1);
        Parallel.For(0, 64, i =>
        {
            if (i % 16 == 0) threaded.Reset();
            else if (i % 8 == 0) _ = threaded.LiveSummary(i * 1000);
            else _ = threaded.Snapshot(i * 1000);
        });
        check(threaded.Snapshot(64_000).VisitedMaps >= 0, "Concurrent snapshots/summaries/resets complete safely");
    }
}
