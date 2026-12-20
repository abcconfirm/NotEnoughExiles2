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
    }
}
