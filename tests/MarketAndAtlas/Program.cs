using System.Globalization;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Pricing;
using NotEnoughExiles2.Overlay.Web;
using NotEnoughExiles2.Overlay.Navigation;
using NotEnoughExiles2.Overlay.Config;
using Entry = NotEnoughExiles2.Core.Game.Poe2CurrencyExchange.StockEntry;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["--update-child"]) { UpdateChecker.Start([]); return; }
if (args is ["--update-parent", var signal]) { UpdateTests.Restart(signal); return; }
if (args is ["--update-child", var name])
{
    UpdateChecker.Start([]);
    using var resumed = EventWaitHandle.OpenExisting(name);
    resumed.Set();
    return;
}
if (args is ["--verify-update"]) { UpdateTests.VerifyRelease(); return; }
UpdateTests.Run();
MarketAndAtlas.ExchangeArbitrageTests.Run();
static void Check(bool pass, string message)
{
    if (!pass) throw new InvalidOperationException(message);
}

// Steam 27464856, I Want Exalted / I Have Chaos. Unpriced remainder excluded.
var offers = ExchangeGuide.Ladder([
    new Entry(164, 1, 164), new Entry(324, 1, 2592), new Entry(163, 1, 652),
    new Entry(160, 1, 37920), new Entry(157, 1, 15700), new Entry(0, 0, 419371)
], false, 8);
Check(offers.Count == 5 && offers[1].CumStock == 2756, "Cumulative want stock");
Check(ExchangeGuide.Summary(offers, []) == "Best 324:1", "One-sided market");
Check(ExchangeGuide.Fill(offers, 1) == "Spend 1 → get 324", "Chaos to Exalted");
Check(ExchangeGuide.Fill(offers, 9) == "Spend 9 → get 2,756", "Depth across two tiers");
Check(ExchangeGuide.Fill(offers, 0) == "", "Blank quantity");
var expensive = ExchangeGuide.Ladder([new Entry(1, 487, 3)], false, 8);
Check(ExchangeGuide.Rate(expensive[0]) == "1:487", "Small rates retain exact units");
Check(ExchangeGuide.Fill(expensive, 1000) == "Spend 974 → get 2  ·  26 left", "Whole lots");
Check(ExchangeGuide.Fill(expensive, 486).StartsWith("No whole lot"), "Insufficient payment");
Check(ExchangeGuide.Fill(expensive, 2000) == "Spend 1,461 → get 3  ·  539 left", "Stock cap");
foreach (var suffix in new[] { "Ezomyte", "Maraketh", "Karui", "EzomytePvP", "MarakethPvP",
                              "KaruiPvP", "Vampire", "Vampire_Arena", "Unclaimed" })
    Check(Poe2Atlas.Classify("Conquerors_Castle_" + suffix) == "Castle", suffix);
foreach (var code in new[] { "MapStronghold", "MapFortress", "Conquerors_EstateSiege", "ChayulaLeague_Tower" })
    Check(Poe2Atlas.Classify(code) != "Castle", code);
Check(Poe2Atlas.Classify("MapUberBoss_JadeCitadel") == "Boss", "Jade Isles is an anomaly boss");
foreach (var metal in new[] { "Copper", "Iron", "Stone" })
    Check(Poe2Atlas.Classify("MapUberBoss_" + metal + "Citadel") == "Citadel", metal + " Citadel");
Check(Poe2Atlas.IsUsableRecruitmentOutpost(Poe2Atlas.RecruitmentOutpostCode, true, false), "Accessible outpost");
Check(!Poe2Atlas.IsUsableRecruitmentOutpost(Poe2Atlas.RecruitmentOutpostCode, false, false), "Locked outpost");
Check(!Poe2Atlas.IsUsableRecruitmentOutpost(Poe2Atlas.RecruitmentOutpostCode, true, true), "Consumed outpost");
Check(Poe2Atlas.CruxState("RitualLeagueBoss", false, false) == "Crux" &&
    Poe2Atlas.CruxState("RitualLeagueBoss", true, false) == "Crux ready" &&
    Poe2Atlas.CruxState("RitualLeagueBoss", false, true) == null &&
    Poe2Atlas.CruxState("MapUberBoss_Ritual", true, false) == null, "Crux of Nothingness states");
List<(int X, int Y)> Hops(int count) => Enumerable.Range(0, count + 1).Select(i => (i, 0)).ToList();
var atlasRoutes = Enumerable.Range(1, 40).ToDictionary(i => (X: i, Y: 0), i => Hops(i % 4 + 1));
atlasRoutes[(100, 0)] = Hops(7);
atlasRoutes[(101, 0)] = Hops(19);
atlasRoutes[(102, 0)] = Hops(0);
var cruxGrids = new HashSet<(int, int)> { (100, 0), (101, 0), (102, 0) };
var drawn = Poe2Atlas.RoutesToDraw(atlasRoutes, cruxGrids, 0, 30).Select(r => r.Key).ToList();
Check(drawn.Count == 32 && drawn[^1] == (100, 0) && drawn[^2] == (101, 0),
    "Distant Crux routes survive the limit, with the closest on top");
Check(Poe2Atlas.RoutesToDraw(atlasRoutes, cruxGrids, 10, 30).Select(r => r.Key).ToList() is var near &&
    near.Contains((100, 0)) && !near.Contains((101, 0)), "The hop limit still applies to a Crux");
Check(Poe2Atlas.Classify("PlayerAtlasHideout") == Poe2Atlas.PlayerHideoutKind, "Player hideout");
Check(Poe2Atlas.RewardTag("Greater Jeweller's Orb") == "Reward: Greater Jeweller's Orb" && Poe2Atlas.RewardTag("Göttliche Sphäre") != null &&
    new[] { "", "ab", "123", " Orb", "Orb\u0001x", "Orb\uE000", "Orb\uD800", new string('a', 96) }.All(t => Poe2Atlas.RewardTag(t) == null),
    "Hideout rewards accept only clean names");
var rewardNode = default(Poe2Atlas.AtlasNodeLive) with { Kind = Poe2Atlas.PlayerHideoutKind, Tags = ["Breach", "Reward: Divine Orb"] };
Check(rewardNode.CityLabel(Poe2Atlas.PlayerHideoutKind) == "Player Hideout - Divine Orb" &&
    (rewardNode with { Tags = ["Breach"] }).CityLabel(Poe2Atlas.PlayerHideoutKind) == "Player Hideout" &&
    rewardNode.CityLabel("Breach") == "Breach", "Hideout label shows only a real reward");
Check(Poe2Atlas.Classify("PlayerAtlasHideoutInert") == "Normal", "Inert hideout excluded");
var cityMap = default(Poe2Atlas.AtlasNodeLive) with { Kind = "Normal", MapCode = "MapPit", Biome = 7 };
var allCities = new HashSet<string> { "All Cities" };
Check(cityMap.CityLabel(Poe2Atlas.AllCities) == "Faridun City" && cityMap.CityLabel("Breach") == "Breach",
    "All Cities arrows identify the specific city and keep other labels intact");
Check(cityMap.MatchCity(allCities) == "All Cities" &&
    cityMap.MatchCity(new(StringComparer.OrdinalIgnoreCase) { "faridun city (biome)" }) == Poe2Atlas.Faridun,
    "City filters use the biome, independently of the map name");
Check((cityMap with { Biome = 6 }).CityRule == "Ezomyte City (biome)" &&
    (cityMap with { Biome = 8 }).CityRule == "Vaal City (biome)" &&
    (cityMap with { Biome = 8 }).MatchCity(new() { "Vaal City" }) == null,
    "City biomes stay separate from the Vaal City map filter");
Check((cityMap with { Biome = 4, MapName = "Vaal City" }).MatchCity(allCities) == null &&
    (cityMap with { Kind = "Citadel" }).MatchCity(allCities) == null &&
    (cityMap with { MapCode = "" }).MatchCity(allCities) == null &&
    (cityMap with { Biome = 255 }).MatchCity(allCities) == null,
    "Only resolved ordinary maps in verified city biomes match");
var modResolver = MonsterModResolver.Shared;
var modEntries = modResolver.BuildCatalog(["MonsterManaSiphonAura1", "MonsterNewPatchMod2"]);
Check(modEntries.Any(m => m.Id == "MonsterManaSiphonAura1" && m.Label == "Mana Siphoner" && m.Seen),
    "Observed monster mod uses curated English label and original ID");
Check(modEntries.Any(m => m.Id == "MonsterNewPatchMod2" && m.Label == "New Patch Mod" && m.Seen),
    "Unknown live mod gets a readable fallback and retains its ID");
Check(modEntries.Any(m => m.Id == "MonsterDamageGainedAsFire1" && !m.Seen), "Unseen known monster mods are discoverable");
var monolith = RuneMonolithCatalog.Instance;
var power = monolith.Offers(32, 4, 6, false, 80);
Check(power.Count == 2 && power.Any(o => o.Name == "Sovereign Alloy") && power.Any(o => o.Name == "Void Flux"),
    "Power monolith, six holes, anchor at hole five");
Check(monolith.Offers(-1, 0, 6, false, 80).Count == 0, "Failed anchor must not predict unique offers");
Check(monolith.Offers(32, -1, 6, false, 80).Count == 0, "Invalid negative anchor position");
Check(monolith.Offers(32, 6, 6, false, 80).Count == 0, "Anchor outside hole count");
Check(monolith.Offers(-1, -1, 6, true, 80).Count > 0, "Actual unique monolith still predicts offers");
Check(monolith.TryFindRuneIndex("Power", out var powerIndex) && powerIndex == 32, "Rune name lookup");
var overCap = new VitalStruct { Max = 1952, Current = 2879, ReservedFraction = 0, ReservedFlat = 0 };
Check(overCap.LooksValidAtKnownOffset() && !overCap.LooksValid(), "Known vital offset tolerates transient over-cap life");
overCap.ReservedFraction = 10001;
Check(!overCap.LooksValidAtKnownOffset(), "Known vital offset rejects invalid reservation");

var undead = new Poe2Battlefield.TroopInfo("Ghoul", "Skulking Ghoul", "", [], ["Undead", "Melee"], []);
var knight = new Poe2Battlefield.TroopInfo("Knight", "Hedge Knight", "", ["EffectiveUndead"], ["Human", "Melee"], []);
var archer = new Poe2Battlefield.TroopInfo("Archer", "Archer", "", [], ["Ranged"], []);
var snapshot = new Poe2Battlefield.Snapshot(true, false, 100, 100,
    Enumerable.Range(1, 8).Select(i => new Poe2Battlefield.PlayerSlot(i, i == 8 ? 1 : 100,
        i == 1 ? knight : archer, 0, 0, 100, 100)).ToArray(),
    [new Poe2Battlefield.EnemySquad(0, true, 100, undead)]);
var plan = BattlefieldAdvisor.Solve(snapshot, false);
Check(plan.Cells.Count(c => c.Unit != null) == 8 && plan.Cells.Select(c => c.Unit!.SlotIndex).Distinct().Count() == 8,
    "All troops assigned to distinct slots");
Check(plan.Cells.Any(c => c.Lane == 0 && c.IsFront && c.Unit?.SlotIndex == 1), "Anti-undead knight counters enemy front");
var siegePlan = BattlefieldAdvisor.Solve(snapshot, true);
Check(siegePlan.Cells.Single(c => c.Code == "B3").IsSiege && siegePlan.Badges.Count(b => b.TargetCode == "BENCH") == 1,
    "Siege reserves B3 and benches one troop");
var rooms = RoomLandmarkCatalog.ForArea("G1_2");
Check(rooms.Any(r => r.Label.Contains("Beira") && RoomLandmarkCatalog.Matches(r, "Metadata/Terrain/Rooms/boss_hagwitch.arm")),
    "AreaGraph area-specific room targets loaded");
Check(!rooms.Any(r => RoomLandmarkCatalog.Matches(r, "Metadata/Terrain/Rooms/Overlays/boss_hagwitch.arm")),
    "Decorative overlay rooms excluded");
Check(RadarTargetCatalog.Shared.TryMatchTile("G1_2", "Metadata/Terrain/Woods/AreaTransitions/Clearfell_OldForest_Transition_01.tdt") == "The Grelwood",
    "Community tile catalog loads the area-specific exit");
Check(RadarTargetCatalog.Shared.TryMatchTile("G1_1", "Metadata/Terrain/Unrelated.tdt", "EncampmentFront") == "Clearfell Encampment" &&
    RadarTargetCatalog.Shared.TryMatchTile("G1_1", "Metadata/Terrain/EncampmentFront_prop.tdt") == null,
    "Short tile alias matches the validated detail name, not unrelated terrain paths");
var routeGrid = new byte[12 * 12];
Array.Fill(routeGrid, (byte)1);
for (var y = 0; y < 12; y++) routeGrid[y * 12 + 5] = 0;
var routeTerrain = new Poe2Live.TerrainData(routeGrid, 12, 12);
var planner = new NotEnoughExiles2.Core.Pathfinding.PathPlanner();
Check(planner.Plan(routeTerrain, (1, 6), (10, 6)).Count == 0, "Full routes retain their existing unreachable behavior");
var partialRoute = planner.Plan(routeTerrain, (1, 6), (10, 6), allowPartialFallback: true);
Check(partialRoute.Count >= 2 && partialRoute[^1].x == 4 && partialRoute[^1].y == 6,
    "Optional partial route stops at the closest walkable point without crossing a wall");

// Campaign landmark snapping and room/tile precedence from PR #15.
var snapCells = new byte[46 * 46];
snapCells[12 * 46 + 24] = 1;
var snapTerrain = new Poe2Live.TerrainData(snapCells, 46, 46);
var snapped = LandmarkSnapper.ComputeClusterCenter([(0, 0)], 23, snapTerrain);
Check(snapped == new System.Numerics.Vector2(24, 12), "Blocked landmark snaps to nearest walkable cell");
var weightedCells = new byte[46 * 46];
weightedCells[12 * 46 + 35] = 1;
Check(LandmarkSnapper.ComputeClusterCenter([(0, 0), (1, 0)], 23, new(weightedCells, 46, 46)) ==
    new System.Numerics.Vector2(35, 12), "Walkable cluster tile is preferred over decorative blocked cells");
var stableMarker = new Poe2Live.Landmark("Exit", "exit.tdt", new(24, 12), 1, "Exit", StableCenter: new(0, 0));
Check(stableMarker.Key == "exit.tdt@0,0", "Snapping keeps the original terrain cluster identity");
var troubled = RadarTargetCatalog.Shared.TryMatchRoomDetails("G3_3", "Metadata/Terrain/Jungle/Rooms/landmark_01.arm");
var troubledFallback = RadarTargetCatalog.Shared.TryMatchTileRule("G3_3", "Metadata/Terrain/Jungle/JungleExterior/RuinedThinwall/JungleDepths_Cv_FootwallEnd_01.tdt");
Check(troubled is not null && troubledFallback is not null && troubled.EntryIndex == troubledFallback.EntryIndex && troubledFallback.IsAlternative,
    "Troubled Camp room and decorative fallback share one target entry");
var campRoom = new Poe2Live.Landmark("camp", "camp.arm", new(20, 20), 4, "Troubled Camp", true, troubled!.EntryIndex);
var campTile = new Poe2Live.Landmark("wall", "wall.tdt", new(24, 20), 1, "Troubled Camp", true, troubled.EntryIndex, true);
var otherTile = new Poe2Live.Landmark("exit", "exit.tdt", new(21, 20), 1, "Exit");
var explicitTile = campTile with { Path = "user-wall.tdt", CuratedName = "My Camp Marker", UserDefined = true };
var roomCandidates = new List<RoomLandmarkMerger.Candidate> { new(campRoom, 0, 0, 45, 45, "camp", 1) };
var mergedRooms = RoomLandmarkMerger.Merge([campTile, otherTile, explicitTile], roomCandidates);
Check(!mergedRooms.Contains(campTile) && mergedRooms.Contains(campRoom) && mergedRooms.Contains(otherTile) && mergedRooms.Contains(explicitTile),
    "Primary room suppresses its alternate wall only, preserving exits and user markers");
var exactUserTile = explicitTile with { CuratedName = "Troubled Camp" };
Check(RoomLandmarkMerger.Merge([campTile, exactUserTile], roomCandidates).SequenceEqual([exactUserTile]),
    "An explicit same-objective user marker takes precedence within the room");
Check(RoomLandmarkMerger.Merge([campTile], [roomCandidates[0] with { Marker = campRoom with { CatalogAlternative = true } }, roomCandidates[0]])
    .SequenceEqual([campRoom]), "Duplicate room bounds retain the primary catalog match");
Check(RoomLandmarkMerger.Merge([campTile], [roomCandidates[0], roomCandidates[0] with { Marker = campRoom with { Path = "second.arm" }, Left = 70, Right = 90 }])
    .SequenceEqual([campTile]), "Excessive room matches leave the valid tile fallback available");
var genericBoss = new RoomLandmarkMerger.Candidate(new("boss", "boss.arm", new(12, 12), 4, "Boss Room"), 0, 0, 23, 23, "boss", 0);
Check(RoomLandmarkMerger.Merge([], [genericBoss, genericBoss with { Marker = genericBoss.Marker with { Path = "boss2.arm" }, Left = 70, Right = 93 }]).Count == 0,
    "Ambiguous generic boss room markers are suppressed");
Check(RadarTargetCatalog.Shared.TryMatchRoom("G2_8", "Metadata/Terrain/Rooms/Overlays/overlay_superman.arm") == null,
    "Speculative overlay rooms never become automatic targets");

// Category selection, deterministic live marker replacement, completion and manual overrides.
var exitsOnly = new AutoRadarSettings { Enabled = true, Transitions = true, Bosses = false, Waypoints = false,
    Checkpoints = false, Rewards = false, Mechanics = false };
var waypointTile = new NavTarget("t:wp", "Waypoint", new(10, 10), "Metadata/Terrain/Waypoint.tdt", false);
var waypointLive = new NavTarget("e:20", "Waypoint", new(12, 10), "Metadata/MiscellaneousObjects/Waypoint", true);
var exitTile = new NavTarget("t:exit", "Buried Shrines", new(80, 80), "Metadata/Terrain/AreaTransitions/exit.tdt", false);
var waygate = new NavTarget("t:waygate", "WaygateDevice", new(10, 20), "Metadata/Terrain/WaygateDevice.tdt", false, AutoPath: true);
var shrine = new NavTarget("e:40", "Shrine", new(80, 82), "Metadata/MiscellaneousObjects/Shrine", true);
var reward = new NavTarget("t:reward", "Fallen Dekhara (+2 Passive Skill Points)", new(50, 50), "dekhara.arm", false, IsCommunity: true);
var rewardLive = new NavTarget("e:51", reward.Name, new(51, 50), "Metadata/Chests/SpireCorpseChest", true, IsChest: true, IsCommunity: true);
Check(AutoRadarMatcher.ShouldAutoSelect(exitTile, exitsOnly) && !AutoRadarMatcher.ShouldAutoSelect(waygate, exitsOnly) &&
    !AutoRadarMatcher.ShouldAutoSelect(shrine, exitsOnly) && !AutoRadarMatcher.ShouldAutoSelect(reward, exitsOnly),
    "Exits-only mode ignores waygates, shrines, and quest rewards even with legacy auto-path flags");
Check(AutoRadarMatcher.ShouldAutoSelect(reward, exitsOnly with { Transitions = false, Rewards = true }), "Campaign rewards are independently selectable");
Check(!AutoRadarMatcher.ShouldAutoSelect(shrine with { AutoEligible = false }, exitsOnly with { Mechanics = true }), "Other feature gates remain authoritative");
var nav = new CampaignNavigationState();
var selection = new List<string>();
var wps = exitsOnly with { Transitions = false, Waypoints = true };
var active = nav.CleanTargets([waypointTile], [], true);
nav.Sync(selection, active, wps, default, 8, _ => false);
Check(selection.SequenceEqual([waypointTile.Id]), "Auto-radar selects the preloaded waypoint");
active = nav.CleanTargets([waypointTile, waypointLive], [], true);
nav.Reconcile(selection, active, new HashSet<uint>(), true);
nav.Sync(selection, active, wps, default, 8, _ => false);
Check(selection.SequenceEqual([waypointLive.Id]) && active.All(t => t.Id != waypointTile.Id), "Live waypoint replaces tile marker and route");
active = nav.CleanTargets([waypointTile], [], true);
nav.Reconcile(selection, active, new HashSet<uint>(), true);
Check(selection.SequenceEqual([waypointTile.Id]), "Out-of-range waypoint falls back to the static route");
selection.Clear(); nav.Dismiss(waypointTile.Id);
active = nav.CleanTargets([waypointTile, waypointLive], [], true);
nav.Sync(selection, active, wps, default, 8, _ => false);
Check(selection.Count == 0, "A manually dismissed waypoint remains dismissed when the live entity appears");
selection.Add(exitTile.Id); nav.MarkManual(exitTile.Id);
nav.Sync(selection, [waypointLive, exitTile], wps with { Enabled = false }, default, 8, _ => false);
Check(selection.SequenceEqual([exitTile.Id]), "Turning category auto-radar off preserves manual routes");
selection.Clear(); nav.ClearAutomatic(); nav.Sync(selection, [waypointLive], wps with { Enabled = false }, default, 8, _ => false);
nav.Sync(selection, [waypointLive], wps, default, 8, _ => false);
Check(selection.SequenceEqual([waypointLive.Id]), "Re-enabling auto-radar resumes after clearing routes");
var completionNav = new CampaignNavigationState();
var completedChest = new NavTarget("e:999", "Ordinary Chest", exitTile.Grid, "Metadata/Chests/Normal", true, IsChest: true);
Check(completionNav.CleanTargets([exitTile, reward], [completedChest], true).Count == 2,
    "Unrelated opened chest near an exit cannot retire the exit");
Check(completionNav.CleanTargets([reward, exitTile], [rewardLive], true).SequenceEqual([exitTile]), "Opened quest chest retires its matching static objective");
Check(completionNav.CleanTargets([exitTile, reward], [], true).SequenceEqual([exitTile]), "Completed marker stays retired when the entity leaves range");
var statueA = new NavTarget("e:2", "Zicoatl", new(10, 10), "boss", true, IsUniqueBoss: true);
var statueB = statueA with { Id = "e:100", Grid = new(40, 40) };
Check(AutoRadarMatcher.BossDuplicates([statueB, statueA]).GetValueOrDefault(statueB.Id) == statueA.Id, "Multi-statue bosses retain the lowest stable entity ID");

// Ritual Grind: draw-only ordering of ritual altars + bosses, retirement and priority.
Check(AutoRadarMatcher.IsRitualAltarMetadata("Metadata/MiscellaneousObjects/LeagueRitual/RitualRuneObject") &&
      AutoRadarMatcher.IsRitualAltarMetadata("Metadata/Terrain/Leagues/Ritual/RitualAltar.tdt") &&
      !AutoRadarMatcher.IsRitualAltarMetadata("Metadata/MiscellaneousObjects/LeagueRitual/RitualRuneLight") &&
      !AutoRadarMatcher.IsRitualAltarMetadata("Metadata/Monsters/LeagueRitual/RitualRuneMonster") &&
      !AutoRadarMatcher.IsRitualAltarMetadata("Metadata/MiscellaneousObjects/StashSkins/RitualStashAdditive"),
    "Ritual altar metadata excludes lights, monsters and stash skins");
var rune = new Poe2Live.EntityDot(822, 0, new(731.5f, 483.5f), default, Poe2Live.EntityCategory.Other,
    "Metadata/Terrain/Leagues/Ritual/RitualRuneObject", 0, 0, false, 0, Poe2Live.Rarity.NonMonster, false);
var interaction = rune with { Id = 821, Metadata = "Metadata/Terrain/Leagues/Ritual/RitualRuneInteractable", Poi = true };
var otherRune = rune with { Id = 833, Grid = new(541.5f, 1131.5f) };
var clearedLocations = new HashSet<System.Numerics.Vector2>();
Check(AutoRadarMatcher.CompletedRitualIds([rune, interaction], clearedLocations).Count == 0,
    "An unfinished ritual remains available");
Check(AutoRadarMatcher.CompletedRitualIds([rune, interaction with { IconComplete = true }, otherRune,
    rune with { Id = 946, Metadata = "Metadata/Terrain/Leagues/Ritual/BloodPool" }], clearedLocations).SetEquals([821u, 822u]),
    "Completed interactable retires both altar IDs and leaves other locations and effects alone");
Check(AutoRadarMatcher.CompletedRitualIds([rune, otherRune], clearedLocations).SetEquals([822u]) &&
      AutoRadarMatcher.CompletedRitualIds([rune], new()).Count == 0,
    "Ritual stays cleared after the interactable unloads, only in its own instance");
var ritualA = new NavTarget("e:10", "Ritual Altar", new(20, 0), "Metadata/MiscellaneousObjects/LeagueRitual/RitualRuneObject", true);
var ritualB = new NavTarget("e:11", "Ritual Altar", new(0, 20), "Metadata/MiscellaneousObjects/LeagueRitual/RitualRuneObject", true);
var ritualBoss = new NavTarget("e:12", "Map Boss", new(1, 0), "Metadata/Monsters/TestBoss", true, IsUniqueBoss: true);
var ritualExit = new NavTarget("t:exit2", "Exit", new(2, 0), "Metadata/Terrain/AreaTransitions/exit.tdt", false);
var ritualSettings = new AutoRadarSettings { Enabled = false, Transitions = false, Bosses = false, Waypoints = false,
    Checkpoints = false, Rewards = false, Mechanics = false, RitualGrind = true };
Check(AutoRadarMatcher.ShouldAutoSelect(ritualA, ritualSettings) && AutoRadarMatcher.ShouldAutoSelect(ritualBoss, ritualSettings) &&
      !AutoRadarMatcher.ShouldAutoSelect(ritualExit, ritualSettings) && !AutoRadarMatcher.ShouldAutoSelect(ritualA, ritualSettings with { RitualGrind = false }),
    "Ritual Grind selects altars and bosses regardless of category filters, and nothing else");
var planA = new NavTarget("e:1", "Boss A", new(1, 0), "Metadata/Monsters/A", true, IsUniqueBoss: true);
var planB = new NavTarget("e:2", "Boss B", new(-6, 6), "Metadata/Monsters/B", true, IsUniqueBoss: true);
var planC = new NavTarget("e:3", "Boss C", new(-6, -6), "Metadata/Monsters/C", true, IsUniqueBoss: true);
var planD = new NavTarget("e:4", "Boss D", new(8, 8), "Metadata/Monsters/D", true, IsUniqueBoss: true);
var ritualPlan = RitualGrindPlanner.Order(new(0, 0), [planD, planB, ritualExit, planA, planC]);
Check(ritualPlan.SequenceEqual(["e:1", "e:3", "e:2", "e:4"]),
    "Ritual Grind planner uses nearest-neighbour + 2-opt and skips non-targets");
var grind = new RitualGrindPlanner();
var across = ritualA with { Grid = new(6, 1) };
var nearby = ritualB with { Grid = new(1, 1) };
var bossEnd = ritualBoss with { Grid = new(9, 1) };
var isolated = grind.Plan(planner, routeTerrain, (4, 1), [across, nearby, bossEnd]);
Check(isolated.Order.SequenceEqual([nearby.Id]) && isolated.Rest.Count == 0,
    "Ritual route never joins disconnected stops across a wall");
var detourCells = routeGrid.ToArray();
detourCells[10 * 12 + 5] = 1;
var detour = new Poe2Live.TerrainData(detourCells, 12, 12);
var tour = grind.Plan(planner, detour, (4, 1), [across, nearby, bossEnd]);
Check(tour.Order.SequenceEqual([bossEnd.Id, across.Id, nearby.Id]) &&
      tour.First[^1] == (9, 1) && tour.First.Any(p => p.y >= 10) && tour.Rest.Any(p => p.y >= 10) &&
      tour.Rest.Contains((6, 1)) && tour.Rest[^1] == (1, 1),
    "One continuous ritual tour reaches the boss first, then the altars, following the gap");
var bossRoomEnd = new NavTarget("t:room", "Boss Room", new(9, 1), "Metadata/Terrain/Rooms/Unique/boss_01.arm", false);
Check(grind.Plan(planner, detour, (4, 1), [across, nearby, bossRoomEnd]).Order[0] == bossRoomEnd.Id &&
      grind.Plan(planner, detour, (9, 1), [across, nearby, bossRoomEnd with { Visited = true }]).Order
          .SequenceEqual([across.Id, nearby.Id, bossRoomEnd.Id]),
    "Boss room comes first until reached, then no longer holds up the altars");
var remainingTour = grind.Plan(planner, detour, (1, 1), [across, bossEnd]);
Check(remainingTour.Order.SequenceEqual([bossEnd.Id, across.Id]) && remainingTour.Rest[^1] == (6, 1),
    "Cleared altar drops out of the remaining terrain tour");
var ritualNav = new CampaignNavigationState();
var ritualSel = new List<string>();
var ritualTargets = new[] { ritualA, ritualB, ritualBoss, ritualExit };
ritualNav.Sync(ritualSel, ritualTargets, ritualSettings, new(0, 0), 8, _ => false);
Check(ritualSel.SequenceEqual(["e:12", "e:10", "e:11"]), "Ritual Grind auto-selects the fastest visit order");
var farBoss = ritualBoss with { Grid = new(300, 300) };
var farRoom = bossRoomEnd with { Grid = new(300, 300) };
Check(RitualGrindPlanner.Order(new(0, 0), [ritualA, ritualB, farBoss]).SequenceEqual(["e:12", "e:10", "e:11"]),
    "A distant boss still comes before nearby altars");
var bossFirstNav = new CampaignNavigationState();
var bossFirst = new List<string>();
bossFirstNav.Sync(bossFirst, [ritualA, farRoom], ritualSettings, new(0, 0), 8, _ => false);
Check(bossFirst.SequenceEqual([farRoom.Id, ritualA.Id]), "Ritual Grind starts at the boss room");
bossFirstNav.Sync(bossFirst, [ritualA, farRoom], ritualSettings, new(290, 300), 8, _ => false);
bossFirstNav.Sync(bossFirst, [ritualA, farRoom], ritualSettings, new(100, 100), 8, _ => false);
Check(bossFirst.SequenceEqual([ritualA.Id, farRoom.Id]), "A reached boss room stays behind the altars");
bossFirstNav.Sync(bossFirst, [ritualA, farRoom, farBoss], ritualSettings, new(100, 100), 8, _ => false);
Check(bossFirst.Contains(farBoss.Id) && RitualGrindPlanner.Order(new(100, 100),
    [ritualA, farRoom with { Visited = true }, farBoss])[0] == farBoss.Id, "A live boss still leads after its room was reached");
ritualSel.Insert(0, "manual"); ritualNav.MarkManual("manual");
ritualNav.Sync(ritualSel, [ritualA, ritualB], ritualSettings, new(0, 19), 8, _ => false);
Check(ritualSel.SequenceEqual(["manual", "e:11", "e:10"]), "Ritual Grind reorders remaining altars from the player while keeping manual routes");
ritualNav.Sync(ritualSel, [ritualA, ritualB], ritualSettings, new(0, 19), 8, _ => false);
ritualSel.Remove("manual");
ritualNav.Sync(ritualSel, [ritualA, ritualB], ritualSettings, new(0, 19), 8, _ => false);
Check(ritualSel.SequenceEqual(["e:11", "e:10"]), "Ritual Grind leaves manual routes in their slots");
var ritualPriority = new List<string>();
var ritualPriorityNav = new CampaignNavigationState();
ritualPriorityNav.Sync(ritualPriority, ritualTargets, ritualSettings with { Enabled = true, Transitions = true }, new(0, 0), 3, _ => false);
Check(ritualPriority.SequenceEqual(["e:12", "e:10", "e:11"]), "Ritual Grind targets fill slots before other automatic routes");
ritualPriorityNav.Sync(ritualPriority, ritualTargets, ritualSettings, new(0, 0), 3, _ => false);
ritualPriorityNav.Reconcile(ritualPriority, [ritualA, ritualB], new HashSet<uint> { 12 }, true);
ritualPriorityNav.Sync(ritualPriority, [ritualA, ritualB], ritualSettings, new(0, 19), 8, _ => false);
Check(ritualPriority.SequenceEqual(["e:11", "e:10"]), "Cleared ritual-grind targets retire and the remaining route replans");
ritualPriorityNav.Sync(ritualPriority, [ritualA, ritualB], ritualSettings with { RitualGrind = false }, new(0, 19), 8, _ => false);
Check(ritualPriority.Count == 0, "Turning Ritual Grind off drops its automatic routes");

var overrideFile = Path.GetTempFileName();
try
{
    File.WriteAllText(overrideFile, "{}");
    var store = new LandmarkStore(overrideFile);
    store.Set("*", "*exit*", "Global exit");
    store.Set("G3_*", "*exit*", "Act 3 exit");
    store.Set("G3_3", "Metadata/Terrain/exit.tdtx:1-y:2", null);
    var suppression = store.LookupOverride("G3_3", "Metadata/Terrain/exit.tdt");
    Check(suppression.Found && suppression.Label == null, "Exact normalized suppression overrides wildcard labels");
    Check(store.LookupOverride("G3_4", "Metadata/Terrain/exit.tdt") == (true, "Act 3 exit"), "Area wildcard wins over global override");
    store.Set("G3_4", "special_door", "Short alias");
    Check(store.LookupOverride("G3_4", "Metadata/Terrain/prop.tdt", "special_door") == (true, "Short alias"), "User short tile alias remains supported");
}
finally { File.Delete(overrideFile); }
Check(DisplayRules.ChestRarityRules(new RadarStyles()).All(r => !r.Enabled) &&
    DisplayRules.ChestRarityRules(new RadarStyles()).Count() == 2, "Normal and magic chest styles are independently opt-in");
Check(!DisplayRules.BuiltInTileRules().Single(r => r.Name == "WaygateDevice").Navigable, "Waygate is visible without a forced default path");
Check(!new PriceResult("Rune", 5, 0, "Runes", -1).LowConfidence(2), "Unknown supply retains existing confidence behavior");
Check(new PriceResult("Unique", 1000, 1, "UniqueWeapons", 1).LowConfidence(2), "Thin supply marked uncertain");

var cache = Path.GetTempFileName();
try
{
    File.WriteAllText(cache, """
        {"Version":2,"League":"Test","FetchedUtc":"2026-12-18T12:00:00Z","ByName":{"Tyranny's Grip":{"Name":"Tyranny's Grip","Exalted":4,"Quantity":100,"Category":"UniqueWeapons"},"Tyranny's Grip\u001fRunemastered Ironhead Spear":{"Name":"Tyranny's Grip","Exalted":200,"Quantity":1,"Category":"UniqueWeapons","Supply":1}},"ByArt":{"TyrannyGrip":{"Name":"Tyranny's Grip","Exalted":4,"Quantity":100,"Category":"UniqueWeapons"},"TyrannyGrip\u001fRunemastered Ironhead Spear":{"Name":"Tyranny's Grip","Exalted":200,"Quantity":1,"Category":"UniqueWeapons","Supply":1}}}
        """);
    var prices = new PriceBook(cache, "Test");
    Check(prices.LastFetchUtc == DateTime.MinValue, "Older pricing cache refreshes for newly supported types");
    Check(prices.TryByName("Tyranny's Grip")?.Exalted == 4, "Unique fallback retains common variant");
    Check(prices.TryByName("Tyranny's Grip", "Runemastered Ironhead Spear")?.Exalted == 200, "Unique variant by name");
    Check(prices.TryByArt("TyrannyGrip", "Runemastered Ironhead Spear")?.Exalted == 200, "Unique variant by art");
    Check(prices.TryByName("\u66b4\u653f\u4e4b\u63e1", "\u7b26\u7149\u9435\u6728\u9577\u77db")?.Exalted == 200,
        "Traditional Chinese item and base names join the correct English price variant");
    Check(prices.TryByArt("TyrannyGrip", "Other Base")?.Exalted == 4, "Unknown variant uses common price");
}
finally { File.Delete(cache); }
var rulesFile = Path.GetTempFileName();
try
{
    File.WriteAllText(rulesFile, "[]");
    var displayRules = new DisplayRules(rulesFile);
    Poe2Live.EntityDot Mob(params string[] mods) => new(1, 0, default, default, Poe2Live.EntityCategory.Monster,
        "Metadata/Monsters/Test", 100, 100, false, 0, Poe2Live.Rarity.Rare, false, Mods: mods);
    displayRules.Replace([new DisplayRule { Name = "Combo", Categories = ["Monster"], Mods = ["Fire+Projectiles", "ManaSiphon"] }]);
    Check(displayRules.Resolve(Mob("ExtraFire")) is null, "One AND term cannot match");
    Check(displayRules.Resolve(Mob("ExtraFire", "ExtraProjectiles")) is not null, "Both AND terms on one monster match");
    Check(displayRules.Resolve(Mob("ManaSiphonAura")) is not null, "Alternative OR clause matches");
    displayRules.Replace([new DisplayRule { Name = "Malformed", Categories = ["Monster"], Mods = ["+"] }]);
    Check(displayRules.Resolve(Mob("AnyMod")) is null, "Malformed mod filter must fail closed");
}
finally { File.Delete(rulesFile); }
// Classic Expedition marker classification, order-sensitive scoring, warning avoidance & high-value monolith pathing
Check(Poe2Expedition.ClassifyMarker("Metadata/Terrain/Doodads/Leagues/Expedition/elitemarker_02.ao") == Poe2Expedition.TargetKind.RunicMonster, "Runic marker");
Check(Poe2Expedition.ClassifyMarker("Metadata/Terrain/Doodads/Leagues/Expedition/ChestMarkers/ChestCurrency.ao") == Poe2Expedition.TargetKind.ChestCurrency, "Currency chest marker");
Check(Poe2Expedition.ClassifyMarker("Metadata/Terrain/Doodads/Leagues/Expedition/monstermarker.ao") == Poe2Expedition.TargetKind.NormalMonster, "Normal monster marker");

var expSnap = new Poe2Expedition.Snapshot(
    HasEncounter: true, Detonated: false, IsLogbook: true,
    DetonatorGrid: new(100, 100), DetonatorWorld: new() { X = 1087, Y = 1087, Z = 0 },
    TotalExplosives: 3, RemainingExplosives: 3, RadiusBonusPct: 0, RangeBonusPct: 0,
    AutoRadiusGrid: 30f, AutoRangeGrid: 87f,
    Remnants:
    [
        new(1, new(140, 100), new() { X = 1522, Y = 1087, Z = 0 }, ["ExpeditionRelicUpsidePackSize", "ExpeditionRelicUpsideItemRarityMonster"]),
        new(2, new(140, 160), new() { X = 1522, Y = 1739, Z = 0 }, ["ExpeditionRelicDownsideImmunePhysicalDamage", "ExpeditionRelicUpsideLogbookQuantity"]),
    ],
    Targets:
    [
        new(10, new(200, 100), new() { X = 2174, Y = 1087, Z = 0 }, Poe2Expedition.TargetKind.RunicMonster, "elitemarker.ao"),
        new(11, new(205, 105), new() { X = 2228, Y = 1141, Z = 0 }, Poe2Expedition.TargetKind.RunicMonster, "elitemarker.ao"),
        new(12, new(140, 162), new() { X = 1522, Y = 1761, Z = 0 }, Poe2Expedition.TargetKind.RunicMonster, "elitemarker.ao"),
    ],
    PlacedExplosives: []);

GrandExpeditionTests.Run(expSnap);
var expCfg = new ExpeditionPlanner.Config
{
    WarnKeys = new HashSet<string>(["ImmunePhysical"], StringComparer.OrdinalIgnoreCase),
    MaxSearchSeconds = 0.6f,
    SearchThreads = 2,
    PopulationSize = 40,
};
var orderRemnantFirst = ExpeditionPlanner.Evaluate(expSnap, null, expCfg, [new(140, 100), new(200, 100)]);
var orderLootFirst    = ExpeditionPlanner.Evaluate(expSnap, null, expCfg, [new(200, 100), new(140, 100)]);
Check(orderRemnantFirst.TotalScore > orderLootFirst.TotalScore, "Order-sensitive scoring: hitting upside remnant before runic loot scores higher");
var hitWarn = ExpeditionPlanner.Evaluate(expSnap, null, expCfg, [new(140, 160), new(200, 100)]);
Check(hitWarn.TotalWarningsHit == 1 && hitWarn.TotalScore == 0, "Warning remnant zeroes subsequent loot score");
var solvedExp = ExpeditionPlanner.SolveAsync(expSnap, null, expCfg).GetAwaiter().GetResult();
Check(solvedExp.Steps.Count == 3 && solvedExp.TotalWarningsHit == 0 && solvedExp.TotalScore >= orderRemnantFirst.TotalScore * 0.99,
    "Genetic solver avoids physical immune remnant and maximizes upside-boosted runic loot");

var monoSnap = expSnap with
{
    TotalExplosives = 5,
    RemainingExplosives = 5,
    Targets = [
        ..expSnap.Targets,
        new(0x7F000001u, new(320, 100), new() { X = 3478, Y = 1087, Z = 0 }, Poe2Expedition.TargetKind.Monolith, "Expedition2Encounter", 222.0, "Perfect Jeweller's Orb"),
    ],
};
var solvedMono = ExpeditionPlanner.SolveAsync(monoSnap, null, expCfg).GetAwaiter().GetResult();
Check(solvedMono.TotalWarningsHit == 0 && solvedMono.TotalMonolithEx >= 220.0,
    "High-value far Monolith (222 ex) pulls multi-explosive chain to capture it");
var blockedTerrain = new Poe2Live.TerrainData(new byte[300 * 300], 300, 300);
var blockedExp = ExpeditionPlanner.SolveAsync(expSnap, blockedTerrain, expCfg).GetAwaiter().GetResult();
Check(blockedExp.Steps.Count == 0, "Impossible terrain never produces a fabricated placement");
var onlyRelic = expSnap with { Targets = [], Remnants = [expSnap.Remnants[0]] };
Check(ExpeditionPlanner.SolveAsync(onlyRelic, null, expCfg).GetAwaiter().GetResult().TotalWarningsHit == 0,
    "Remnants without loot are handled safely");
Check(ExpeditionPlanner.MatchWarningReason([], new HashSet<string>()) == "Unresolved remnant",
    "Unknown remnant mods are avoided until read");
using (var cancelled = new CancellationTokenSource())
{
    cancelled.Cancel();
    Check(ExpeditionPlanner.SolveAsync(expSnap, null, expCfg, ct: cancelled.Token).GetAwaiter().GetResult().Steps.Count == 0,
        "Cancelled search does not fabricate a route");
}
Check(!new NotEnoughExiles2.Overlay.Config.ExpeditionSettings().Enabled &&
    !new NotEnoughExiles2.Overlay.Config.ExpeditionSettings().HideNavPathsInExpedition, "Planner and navigation suppression are opt-in");
Check(ExpeditionSettings.CalculateHotkeyVk(new ExpeditionSettings().CalculateHotkey) == 0x74 &&
    ExpeditionSettings.CalculateHotkeyVk("F7") == 0 && ExpeditionSettings.CalculateHotkeyVk("F8") == 0 &&
    ExpeditionSettings.CalculateHotkeyVk("F9") == 0 && ExpeditionSettings.CalculateHotkeyVk("Numpad6") == 0x66,
    "Expedition calculate hotkey is configurable without overriding established radar hotkeys");
Check(Poe2.Expedition.MapBaseRangeGrid == 90f && Poe2.Expedition.LogbookBaseRangeGrid == 108f &&
    Poe2.Expedition.MapBaseRadiusGrid == 28f && Poe2.Expedition.LogbookBaseRadiusGrid == 34f,
    "Expedition base geometry uses measured PoE2 map and logbook range/radius");
Check(UiItemPanelClassifier.Classify(["Purchase Items"], 40, 50, 400, 500, 30, 1920, 1080) == UiItemPanelKind.Npc,
    "Vendor panel geometry and title");
Check(UiItemPanelClassifier.Classify(["Guild Stash"], 40, 50, 400, 500, 30, 1920, 1080) == UiItemPanelKind.Stash,
    "Stash panel geometry and title");
Check(UiItemPanelClassifier.Classify(["Stash"], 1200, 50, 400, 500, 30, 1920, 1080) == UiItemPanelKind.Unknown,
    "Player inventory is excluded even if the stash is visible");
Check(UiItemPanelClassifier.Classify(["Purchase Items", "Tribute:"], 40, 50, 400, 500, 30, 1920, 1080) == UiItemPanelKind.Unknown,
    "Ritual reward window is excluded");
Check(UiItemPanelClassifier.Classify(["Inventory"], 1250, 850, 40, 40, 1, 1920, 1080, inventoryGrid: true) == UiItemPanelKind.Inventory &&
    UiItemPanelClassifier.Classify(["Inventory"], 1250, 250, 40, 40, 1, 1920, 1080) == UiItemPanelKind.Unknown,
    "A sparse backpack grid counts for valuation while equipped item sockets do not");
var valuationCfg = new StashValueSettings { Enabled = true, MinLabelEx = 1, HighlightMinEx = 5 };
var currency = new Poe2Live.ItemDetails(11, Poe2Live.Rarity.Normal, true, "Metadata/Items/Currency/Stack", "Stack", 0, [], Stack: 3);
var slot = new Poe2Live.UiItemSlot(UiItemPanelKind.Stash, 51, currency, 100, 100, 40, 40);
var invSlot = slot with { Panel = UiItemPanelKind.Inventory, Item = currency with { ItemAddr = 12, Stack = 2 } };
var panelScan = new Poe2Live.ItemPanelScan([slot, slot with { Element = 52, W = 60 }, invSlot,
    slot with { Item = currency with { ItemAddr = 13 }, InViewport = false }, slot with { Panel = UiItemPanelKind.Npc, Item = currency with { ItemAddr = 14 } }], false);
var valuePanels = NotEnoughExiles2.Overlay.Items.StashValuation.Build(panelScan, valuationCfg,
    _ => new PriceResult("Stack", 2, 100, "Currency", 100), ex => $"{ex} ex", 2);
Check(valuePanels.Count == 2 && valuePanels.Single(p => p.Panel.Panel == UiItemPanelKind.Stash).Panel.Exalted == 6 &&
    valuePanels.Single(p => p.Panel.Panel == UiItemPanelKind.Inventory).Panel.Exalted == 4 &&
    valuePanels.All(p => !p.Panel.Complete && p.Panel.Items == 1) && valuePanels.Sum(p => p.Labels.Count) == 2,
    "Visible-slot valuation uses stack totals and separates panels, skips duplicates, vendor and clipped slots, flags partial scans");
var itemHighlights = NotEnoughExiles2.Overlay.Config.ItemHighlightSettings.CreateDefault();
Check(!itemHighlights.Enabled, "Vendor/stash scanner is opt-in");
itemHighlights.Enabled = true;
var boots = new Poe2Live.ItemDetails(1, Poe2Live.Rarity.Magic, true, "Metadata/Items/Armours/Boots/Boots1", "Boots", 0,
    [new("MovementVelocity1", [15], ["15% increased Movement Speed"])]);
Check(NotEnoughExiles2.Overlay.Items.ItemHighlightEvaluator.Evaluate(boots, UiItemPanelKind.Npc, itemHighlights)?.Rule.Id == "ms-boots",
    "Movement speed vendor preset matches actual rolled values");
var slowBoots = boots with { Mods = [new("MovementVelocity1", [5], ["5% increased Movement Speed"])] };
Check(NotEnoughExiles2.Overlay.Items.ItemHighlightEvaluator.Evaluate(slowBoots, UiItemPanelKind.Npc, itemHighlights) == null,
    "Numeric condition rejects low-roll boots");
var beltRule = new NotEnoughExiles2.Overlay.Config.ItemHighlightRule { Id = "belts", Name = "Belt buyer", Scope = "merchant", ItemTypes = ["Belts"], Rarities = ["Normal"], MaxPrice = 1, PriceCurrency = " Exalted " };
var shop = new NotEnoughExiles2.Overlay.Config.ItemHighlightSettings { Enabled = true, Rules = [beltRule] };
shop.Sanitize();
var belt = new Poe2Live.ItemDetails(1, Poe2Live.Rarity.Normal, true, "Metadata/Items/Belts/FourBelt6", "Heavy Belt", 0, [], PriceNote: "~b/o 1 exalted");
bool ShopHit(Poe2Live.ItemDetails item, UiItemPanelKind panel = UiItemPanelKind.Merchant) => NotEnoughExiles2.Overlay.Items.ItemHighlightEvaluator.Evaluate(item, panel, shop) != null;
Check(ShopHit(belt) && ShopHit(belt with { PriceNote = "~price 0.5 exalted" }), "Belt rule marks normal belts up to the price");
Check(!ShopHit(belt with { PriceNote = "~b/o 2 exalted" }) && !ShopHit(belt with { PriceNote = "~b/o 1 divine" }) &&
    !ShopHit(belt with { PriceNote = null }) && !ShopHit(belt with { PriceNote = "~b/o 1/2 exalted" }) && !ShopHit(belt with { PriceNote = "cheap" }) &&
    !ShopHit(belt with { Rarity = Poe2Live.Rarity.Magic }) && !ShopHit(belt with { Metadata = "Metadata/Items/Rings/FourRing3" }),
    "Belt rule rejects higher or unreadable prices, other currencies, rarities and types");
Check(!ShopHit(belt, UiItemPanelKind.Stash) && !ShopHit(belt, UiItemPanelKind.Npc), "Shop rules stay in player shops");
Check(NotEnoughExiles2.Overlay.Items.ItemHighlightEvaluator.EvaluateTab([belt with { PriceNote = null }, belt, belt], shop)?.Badge == "2" &&
    NotEnoughExiles2.Overlay.Items.ItemHighlightEvaluator.EvaluateTab([belt with { PriceNote = null }], shop) == null, "Closed shop tab shows its number of matches");
shop.Rules[0].Scope = "Both"; shop.Rules[0].MaxPrice = 0;
Check(!ShopHit(belt) && ShopHit(belt, UiItemPanelKind.Stash), "Existing vendor and stash rules do not spread to player shops");
shop.Rules[0].Scope = "Merchant"; shop.HighlightMerchant = false;
Check(!ShopHit(belt), "Player shop switch");
Check(UiItemPanelClassifier.Classify(["Merchant"], 1000, 200, 50, 50, 1, 1920, 1080) == UiItemPanelKind.Merchant &&
    UiItemPanelClassifier.Classify(["Merchant's Stash"], 40, 50, 400, 500, 30, 1920, 1080) == UiItemPanelKind.Stash, "Player shop window title");
var abyssMemory = new AbyssMarkerMemory();
var pit = new Poe2Live.EntityDot(101, (nint)0x1234, new(10, 20), default, Poe2Live.EntityCategory.Other,
    "Metadata/MiscellaneousObjects/Abyss/AbyssFinalNodeBase", 0, 0, true, 0, Poe2Live.Rarity.NonMonster, false);
var abyssDots = new List<Poe2Live.EntityDot> { pit };
abyssMemory.Update(abyssDots, 1, 1, true);
abyssDots.Clear(); abyssMemory.Update(abyssDots, 1, 1, true);
Check(abyssDots.Count == 1 && abyssDots[0].Address == 0, "Remembered Abyss markers never retain a live address");
abyssDots = [pit with { Id = 102, Metadata = "Metadata/MiscellaneousObjects/Abyss/AbyssSubAreaTransition" }];
abyssMemory.Update(abyssDots, 1, 1, true);
Check(abyssDots.Single(d => d.Id == 101).IconComplete, "Depths entrance retires the nearby pit");
abyssDots = [pit with { Id = 103 }]; abyssMemory.Update(abyssDots, 1, 1, true);
Check(abyssDots.Single(d => d.Id == 103).IconComplete && !abyssDots.Any(d => d.Id == 101), "Recreated pit preserves completion and location deduplication");
abyssDots.Clear(); abyssMemory.Update(abyssDots, 2, 2, true);
Check(abyssDots.Count == 0, "Abyss memory clears on area transition");
Check(PriceTierColors.Color(3, 5, 100) == 0xFF8C8C8Cu && PriceTierColors.Color(5, 5, 100) == 0xFF5BB86Au &&
    PriceTierColors.Color(20, 5, 100) == 0xFFFFD43Bu && PriceTierColors.Color(100, 5, 100) == 0xFF00F0FFu &&
    PriceTierColors.Color(2000, 5, 100) == 0xFFFF4DFFu, "All five currency-indexed tiers");
Check(PriceTierColors.Color(2000, 5, 100, true) == 0xFF8C8C8Cu && PriceTierColors.Color(100, 1, 1) == 0,
    "Thin prices stay muted and unavailable rates preserve the normal palette");
RareItemScorer.PrepareAsync().GetAwaiter().GetResult();
const string dexBootBase = "Metadata/Items/Armours/Boots/FourBootsDex6Endgame";
Check(ItemTierTable.Shared.IsLoaded && ItemTierTable.Shared.Tier(dexBootBase, "MovementVelocity6")?.Tier == 1,
    "Embedded item tiers correctly rank the top movement-speed roll for a known base");
var rareSettings = new NotEnoughExiles2.Overlay.Config.RareScoringSettings { Enabled = true };
var strongBoots = RareItemScorer.Score(dexBootBase,
    [new("MovementVelocity6", [35]), new("IncreasedLife9", [95]), new("FireResist8", [45]), new("ChaosResist6", [35])], rareSettings);
var weakBoots = RareItemScorer.Score(dexBootBase, [new("MovementVelocity1", [5])], rareSettings);
Check(strongBoots is { Score: > 0 } && weakBoots is { } weak && strongBoots.Value.Score > weak.Score && !weak.Worth,
    "Bundled build-fit scoring favors higher-tier useful affixes on compatible gear");
PriceBookRegression.Run();
RollPricerTests.Run();
MapGrindTests.Run(Check);
StashTotalTests.Run(Check);

RitualAdvisorTests.Run();
GuidedPlayTests.Run();
MapCuesTests.Run();
CruxPlannerTests.Run(Check);
MonsterRingsTests.Run(Check);
PlayerLabelTests.Run();
CharacterTests.Run();
PanelMapRegression.Run();
BossRoomRoutingChecks.Run();
WindowRulesTests.Run(Check);
ApiServerTests.Run(Check);
HotkeyTests.Run(Check);
foreach (var (w, h) in new[] { (1920, 1080), (1080, 1920) })
{
    var splash = NotEnoughExiles2.Overlay.Gui.SplashScreen.Decode(w, h);
    Check(splash[(h / 2 * w + 5) * 4 + 3] == 255 && splash[(h / 2 * w + w - 5) * 4 + 3] == 255 && splash[^1] == 255,
        $"The splash picture fills a {w}x{h} screen");
}
DataFolderTests.Run(Check);
AtlasPerspectiveTests.Run(Check);
AtlasSearchTests.Run(Check);

WaystoneTabletFixtures.Run(Check);
Console.WriteLine("Exchange, Atlas, Monolith, vital, Battlefield, room, campaign navigation, guided play, stash valuation, waystone/tablet analyzer, price, mod-filter and Expedition regression checks passed.");
