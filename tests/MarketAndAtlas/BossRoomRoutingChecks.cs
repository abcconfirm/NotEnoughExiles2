using POE2Radar.Core.Game;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Navigation;

internal static class BossRoomRoutingChecks
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        // Catalog short-name labels carry transition wording the tile path does not.
        var bossRoom = new Poe2Live.Landmark("boss_01", "Metadata/Terrain/Rooms/Unique/boss_01.arm",
            new(20, 20), 100, "Boss Room", Community: true);
        var room = new RoomLandmarkMerger.Candidate(bossRoom, 0, 0, 45, 45, "Boss Room", 1);
        foreach (var label in new[] { "Boss Transition", "Entrance Down to the Boss", "Boss Stairs" })
        {
            var decoy = new Poe2Live.Landmark("edge", "Metadata/Terrain/Maps/Test/Arena_Edge_01.tdt",
                new(12, 12), 1, label, Community: true);
            var merged = RoomLandmarkMerger.Merge([decoy], [room]);
            Check(merged.Contains(bossRoom) && merged.Contains(decoy),
                $"Transition marker '{label}' must not suppress the Boss Room target");
        }
        var arena = new Poe2Live.Landmark("arena", "Metadata/Terrain/Maps/Test/BossArena_01.tdt",
            new(12, 12), 1, "Boss Arena", Community: true);
        Check(RoomLandmarkMerger.Merge([arena], [room]).SequenceEqual([arena]),
            "Matching non-transition boss arena tile still takes precedence over the room marker");
        var secondRoom = new RoomLandmarkMerger.Candidate(bossRoom with { Path = "boss_02.arm" },
            60, 0, 100, 45, "Boss Room", 1);
        Check(RoomLandmarkMerger.Merge([], [room, secondRoom]).Count == 0,
            "Ambiguous generic Boss Room candidates remain suppressed");

        NavTarget Tile(string name, string path) => new("t:" + path, name, new(10, 10), path, false);
        var roomTarget = Tile("Boss Room", "Metadata/Terrain/Rooms/Unique/boss_01.arm");
        var arenaTarget = Tile("Boss Arena", "Metadata/Terrain/Maps/Test/BossArena_01.tdt");
        var genericBoss = Tile("Boss", "Metadata/Terrain/Maps/Test/BossWall_01.tdt");
        var namedBoss = Tile("Boss - Captain Hartlin", "Metadata/Terrain/Islands/BossArena_02.tdt");
        var transition = Tile("Boss Transition", "Metadata/Terrain/Maps/Test/Arena_Edge_01.tdt");
        var entrance = Tile("Entrance Down to the Boss", "Metadata/Terrain/Maps/Test/Arena_Edge_02.tdt");
        var stairs = Tile("Boss Stairs", "Metadata/Terrain/Maps/Test/StairsUp_01.tdt");
        var exit = Tile("Exit", "Metadata/Terrain/Maps/Test/exit.tdt");
        var liveBoss = new NavTarget("e:700", "Mighty Silverfist", new(14, 14),
            "Metadata/Monsters/Quadrilla/QuadrillaBoss", true, IsUniqueBoss: true);
        var checkpoint = new NavTarget("e:900", "Checkpoint", new(12, 12),
            "Metadata/MiscellaneousObjects/Checkpoints/checkpoint_endgame", true);

        Check(RadarTargetCatalog.Shared.TryMatchRoomDetails("AnyMap", "Metadata/Terrain/Rooms/Unique/checkpoint_01.arm")?.Label == "Checkpoint",
            "Standard checkpoint room stays classified as a checkpoint");
        foreach (var target in new[] { transition, entrance, stairs, exit })
            Check(AutoRadarMatcher.Classify(target) == AutoRadarMatcher.TargetCategory.Transition,
                $"{target.Name} must classify as Transition");
        foreach (var target in new[] { roomTarget, arenaTarget, genericBoss, namedBoss, liveBoss })
            Check(AutoRadarMatcher.Classify(target) == AutoRadarMatcher.TargetCategory.Boss,
                $"{target.Name} stays a Boss target");
        Check(AutoRadarMatcher.Classify(checkpoint) == AutoRadarMatcher.TargetCategory.Checkpoint,
            "Checkpoint stays a Checkpoint target");

        var grind = new AutoRadarSettings { RitualGrind = true };
        var bossesOnly = new AutoRadarSettings { Enabled = true, Transitions = false, Bosses = true,
            Waypoints = false, Checkpoints = false, Rewards = false, Mechanics = false };
        Check(AutoRadarMatcher.ShouldAutoSelect(roomTarget, grind) && AutoRadarMatcher.IsRitualGrindTarget(roomTarget),
            "Pre-spawn Boss Room remains a Ritual Grind target");
        foreach (var target in new[] { transition, entrance, stairs, exit, checkpoint })
            Check(!AutoRadarMatcher.ShouldAutoSelect(target, grind) && !AutoRadarMatcher.IsRitualGrindTarget(target),
                $"{target.Name} must not be a Ritual Grind stop");
        Check(!AutoRadarMatcher.ShouldAutoSelect(transition, bossesOnly) &&
              AutoRadarMatcher.ShouldAutoSelect(transition, bossesOnly with { Transitions = true }),
            "Boss-transition markers follow only the Transitions category, not Bosses");
        Check(AutoRadarMatcher.ShouldAutoSelect(liveBoss, grind) && AutoRadarMatcher.IsRitualGrindTarget(liveBoss),
            "Live unique boss remains a Ritual Grind target");

        var nav = new CampaignNavigationState();
        var preSpawn = new List<string>();
        nav.Sync(preSpawn, [roomTarget, transition, entrance, exit, checkpoint], grind, new(0, 0), 8, _ => false);
        Check(preSpawn.SequenceEqual([roomTarget.Id]),
            "Ritual Grind selects the pre-spawn Boss Room and ignores corridor and checkpoint markers");

        var cleaned = nav.CleanTargets([roomTarget, transition, liveBoss], [], true);
        Check(cleaned.Any(t => t.Id == liveBoss.Id) && cleaned.All(t => t.Id != roomTarget.Id),
            "Live boss shadows the static Boss Room target");
        Check(cleaned.Any(t => t.Id == transition.Id),
            "Transition marker is not conflated with the boss objective");

        // Confirmed completion evidence only comes from the existing live/dead entity reads.
        var liveDot = new Poe2Live.EntityDot(700, 0, new(14, 14), default, Poe2Live.EntityCategory.Monster,
            "Metadata/Monsters/TestBoss", 100, 100, false, 0, Poe2Live.Rarity.Unique, false);
        var deadDot = liveDot with { HpCur = 0 };
        var iconDoneDot = liveDot with { IconComplete = true };
        var noLifeRead = liveDot with { HpCur = 0, HpMax = 0 };
        Check(!AutoRadarMatcher.IsCompleted(liveDot) && AutoRadarMatcher.IsCompleted(deadDot) &&
              AutoRadarMatcher.IsCompleted(iconDoneDot),
            "Dead HP and MinimapIcon CompletedState are completion evidence");
        Check(!AutoRadarMatcher.IsCompleted(noLifeRead),
            "Missing/unread life data is not completion evidence");

        var deadBoss = liveBoss with { IsCommunity = true };
        var ritualAltar = new NavTarget("e:800", "Ritual Altar", new(2, 2),
            "Metadata/MiscellaneousObjects/LeagueRitual/RitualRuneObject", true);
        var manualExit = new NavTarget("t:manual", "Exit", new(80, 80),
            "Metadata/Terrain/Maps/Test/ManualExit.tdt", false);
        static HashSet<uint> Ids(IEnumerable<NavTarget> completed)
        {
            var ids = new HashSet<uint>();
            foreach (var target in completed)
                if (target.IsEntity && target.Id.StartsWith("e:", StringComparison.Ordinal) &&
                    uint.TryParse(target.Id.AsSpan(2), out var id)) ids.Add(id);
            return ids;
        }
        static List<NavTarget> Step(CampaignNavigationState state, List<string> selected,
            IReadOnlyList<NavTarget> candidates, IReadOnlyList<NavTarget> completed,
            AutoRadarSettings settings, System.Numerics.Vector2? player = null)
        {
            var active = state.CleanTargets(candidates, completed, true);
            state.Reconcile(selected, active, Ids(completed), true);
            state.Sync(selected, active, settings, player ?? default, 8, _ => false);
            return active;
        }

        // Ritual Grind: pre-spawn room + arena aliases transfer to the live boss, then a confirmed
        // kill retires every overlapping static alias while keeping a normal altar and transition.
        var grindNav = new CampaignNavigationState();
        var grindSel = new List<string>();
        Step(grindNav, grindSel, [roomTarget, arenaTarget, ritualAltar, transition], [], grind);
        Check(grindSel.ToHashSet().SetEquals([roomTarget.Id, arenaTarget.Id, ritualAltar.Id]),
            "Ritual Grind selects pre-spawn room and arena aliases plus the altar");
        var liveActive = Step(grindNav, grindSel, [roomTarget, arenaTarget, ritualAltar, transition, liveBoss], [], grind);
        Check(grindSel.ToHashSet().SetEquals([liveBoss.Id, ritualAltar.Id]) &&
              liveActive.All(t => t.Id != roomTarget.Id && t.Id != arenaTarget.Id),
            "Live boss replaces every overlapping static alias and keeps the altar");
        var deadActive = Step(grindNav, grindSel, [roomTarget, arenaTarget, ritualAltar, transition], [deadBoss], grind);
        Check(grindSel.SequenceEqual([ritualAltar.Id]) &&
              deadActive.All(t => t.Id != roomTarget.Id && t.Id != arenaTarget.Id) &&
              deadActive.Any(t => t.Id == transition.Id),
            "Confirmed boss kill removes its route and static aliases but preserves altar and transition");
        var refreshedActive = Step(grindNav, grindSel, [roomTarget, arenaTarget, ritualAltar, transition], [], grind);
        Check(grindSel.SequenceEqual([ritualAltar.Id]) &&
              refreshedActive.All(t => t.Id != roomTarget.Id && t.Id != arenaTarget.Id),
            "Retired boss aliases stay gone after the entity disappears and the landmark list refreshes");
        Step(grindNav, grindSel, [roomTarget, arenaTarget, ritualAltar, transition], [], grind);
        Check(grindSel.SequenceEqual([ritualAltar.Id]),
            "Same-instance state keeps boss aliases retired across refreshes and same-hash return");

        // A fresh instance state resets the confirmed completion memory.
        var newInstanceNav = new CampaignNavigationState();
        var newInstanceSel = new List<string>();
        Step(newInstanceNav, newInstanceSel, [roomTarget, arenaTarget, ritualAltar, transition], [], grind);
        Check(newInstanceSel.ToHashSet().SetEquals([roomTarget.Id, arenaTarget.Id, ritualAltar.Id]),
            "A new map instance restores legitimate pre-spawn boss routing");

        // Missing entity alone is not a kill: the known static alias remains a valid fallback.
        var unobservedNav = new CampaignNavigationState();
        var unobservedSel = new List<string>();
        Step(unobservedNav, unobservedSel, [roomTarget, transition], [], grind);
        Step(unobservedNav, unobservedSel, [roomTarget, transition, liveBoss], [], grind);
        Check(unobservedSel.SequenceEqual([liveBoss.Id]), "Live boss replaces the pre-spawn target");
        var unobservedActive = Step(unobservedNav, unobservedSel, [roomTarget, transition], [], grind);
        Check(unobservedSel.SequenceEqual([roomTarget.Id]) && unobservedActive.Any(t => t.Id == roomTarget.Id),
            "An unobserved disappearance falls back to the static alias without claiming a kill");

        // Auto-Radar retires the boss target and keeps the next valid objective selected.
        var autoSettings = new AutoRadarSettings { Enabled = true, Bosses = true, Waypoints = true,
            Transitions = false, Checkpoints = false, Rewards = false, Mechanics = false };
        var waypoint = new NavTarget("t:wp", "Waypoint", new(60, 60), "Metadata/Terrain/Waypoint.tdt", false);
        var autoNav = new CampaignNavigationState();
        var autoSel = new List<string>();
        Step(autoNav, autoSel, [roomTarget, waypoint, transition], [], autoSettings);
        Check(autoSel.ToHashSet().SetEquals([roomTarget.Id, waypoint.Id]),
            "Auto-Radar selects pre-spawn boss room and waypoint, ignoring the transition");
        Step(autoNav, autoSel, [roomTarget, waypoint, transition, liveBoss], [], autoSettings);
        Check(autoSel.ToHashSet().SetEquals([liveBoss.Id, waypoint.Id]),
            "Auto-Radar moves the boss route to the live entity");
        var autoDeadActive = Step(autoNav, autoSel, [roomTarget, waypoint, transition], [deadBoss], autoSettings);
        Check(autoSel.ToHashSet().SetEquals([waypoint.Id]) && autoDeadActive.All(t => t.Id != roomTarget.Id),
            "Auto-Radar drops the killed boss and keeps the next valid objective");
        Step(autoNav, autoSel, [roomTarget, waypoint, transition], [], autoSettings);
        Check(autoSel.ToHashSet().SetEquals([waypoint.Id]),
            "Auto-Radar keeps the static boss alias retired after the entity disappears");

        // With no remaining valid objective the automatic selection clears; manual routes survive.
        var emptyNav = new CampaignNavigationState();
        var emptySel = new List<string>();
        Step(emptyNav, emptySel, [roomTarget, transition], [], grind);
        Step(emptyNav, emptySel, [roomTarget, transition, liveBoss], [], grind);
        Step(emptyNav, emptySel, [roomTarget, transition], [deadBoss], grind);
        Check(emptySel.Count == 0, "A killed boss with no other valid objective clears the automatic route");
        var manualNav = new CampaignNavigationState();
        var manualSel = new List<string> { manualExit.Id };
        manualNav.MarkManual(manualExit.Id);
        Step(manualNav, manualSel, [roomTarget, manualExit], [], grind);
        Step(manualNav, manualSel, [roomTarget, manualExit, liveBoss], [], grind);
        Step(manualNav, manualSel, [roomTarget, manualExit], [deadBoss], grind);
        Check(manualSel.SequenceEqual([manualExit.Id]),
            "Boss completion removes only the boss route and preserves another manual destination");

        // Unrelated unique completion must not retire generic boss markers or unrelated names.
        var unrelated = new NavTarget("e:702", "Unrelated Unique", new(21, 21),
            "Metadata/Monsters/Unrelated", true, IsUniqueBoss: true);
        var unrelatedNav = new CampaignNavigationState();
        var unrelatedKept = unrelatedNav.CleanTargets([roomTarget, arenaTarget], [unrelated], true);
        Check(unrelatedKept.Contains(roomTarget) && unrelatedKept.Contains(arenaTarget),
            "An unrelated unique completion does not retire generic Boss Room/Boss Arena markers");

        // A specifically named boss marker still retires by matching name, while transition stays.
        var namedBossTile = new NavTarget("t:" + "Metadata/Terrain/Maps/Test/BossArena_Warden.tdt",
            "Boss - Test Warden", new(30, 30), "Metadata/Terrain/Maps/Test/BossArena_Warden.tdt", false);
        var namedDead = new NavTarget("e:701", "Test Warden", new(31, 30),
            "Metadata/Monsters/TestWarden", true, IsUniqueBoss: true);
        var namedNav = new CampaignNavigationState();
        var namedActive = namedNav.CleanTargets([namedBossTile, transition], [namedDead], true);
        Check(namedActive.Any(t => t.Id == transition.Id) && namedActive.All(t => t.Id != namedBossTile.Id),
            "Named boss marker retires on matching completion without removing transitions");
    }
}
