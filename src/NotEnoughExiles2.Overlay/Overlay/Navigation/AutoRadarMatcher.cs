using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>Classifies campaign and map objectives for automatic draw-only routes (adapted from PR #15).</summary>
public static class AutoRadarMatcher
{
    public enum TargetCategory { None, Transition, Boss, Waypoint, Checkpoint, Reward, Mechanic }

    private static readonly string[] BossTerms =
        ["boss", "arena", "throne", "executioner", "candlemass", "beira", "devourer", "crowbell", "king in the mists", "asala"];
    private static readonly string[] RewardTerms =
        ["passive", "permanent", "skill gem", "support gem", "spirit gem", "maximum life", "max life",
         "cold resistance", "fire resistance", "lightning resistance", "chaos resistance", "% cold res", "% fire res",
         "% lightning res", "% chaos res", "weapon set", "spirit reward", "+30 spirit", "resistance ring", "quest reward"];
    private static readonly string[] MechanicTerms =
        ["ritual", "breach", "expedition", "strongbox", "essence", "shrine", "abyss", "waygate", "gateway",
         "monolith", "runeshape", "rune", "quest chest", "questchest", "rare chest", "artificer", "landmark_",
         "tools", "lute", "hut", "gallows", "bench", "flask", "riches", "trove", "supplies", "lever", "generator", "altar", "vendor"];
    private static readonly string[] TransitionTerms = ["transition", "entrance", "exit", "stairs", "portal", "miningshaft"];
    private static readonly string[] ExitAliases = ["hall of the dead", "the heart of keth", "dreadnought"];
    private static readonly string[] MechanicEntrances = ["waygatedevice", "gateway", "abysssubarea", "expeditionsubarea"];

    private static string Label(NavTarget target) => target.CanonicalName ?? target.Name ?? "";

    /// <summary>Live Ritual altars (not their light effects or league monsters).</summary>
    public static bool IsRitualAltarMetadata(string? metadata) =>
        !string.IsNullOrEmpty(metadata) &&
        metadata.Contains("Ritual", StringComparison.OrdinalIgnoreCase) &&
        (metadata.Contains("RitualRune", StringComparison.OrdinalIgnoreCase) ||
         metadata.Contains("Altar", StringComparison.OrdinalIgnoreCase)) &&
        !metadata.Contains("Light", StringComparison.OrdinalIgnoreCase) &&
        !metadata.Contains("/Monsters/", StringComparison.OrdinalIgnoreCase);

    public static bool IsRitualAltar(NavTarget target) =>
        target.IsEntity && IsRitualAltarMetadata(target.MatchKey);

    // The interactable reports completion, but its co-located RuneObject stays active even after
    // the interactable unloads. Remember the altar location for this area instance.
    public static HashSet<uint> CompletedRitualIds(List<Poe2Live.EntityDot> entities, HashSet<NumVec2> cleared)
    {
        foreach (var e in entities)
            if (e.IconComplete && IsRitualAltarMetadata(e.Metadata)) cleared.Add(e.Grid);

        var ids = new HashSet<uint>();
        if (cleared.Count > 0)
            foreach (var e in entities)
                if (cleared.Contains(e.Grid) && IsRitualAltarMetadata(e.Metadata)) ids.Add(e.Id);
        return ids;
    }

    /// <summary>Targets routed by Ritual Grind: ritual altars and map bosses (entities or boss-room tiles).</summary>
    public static bool IsRitualGrindTarget(NavTarget target) =>
        IsRitualAltar(target) || Classify(target) == TargetCategory.Boss;

    public static TargetCategory Classify(NavTarget target)
    {
        var name = Label(target);
        var path = target.MatchKey ?? "";
        if (Contains(name, "waypoint") || Contains(path, "waypoint")) return TargetCategory.Waypoint;
        if (Contains(name, "checkpoint") || Contains(path, "checkpoint")) return TargetCategory.Checkpoint;
        // A waygate or a league sub-encounter entrance is a mechanic, even if its name contains "gate".
        if (ContainsAny(name, MechanicEntrances) || ContainsAny(path, MechanicEntrances)) return TargetCategory.Mechanic;
        if (target.IsTransitionEntity || Contains(path, "areatransition") ||
            Contains(path, "/rooms/unique/exit") || Contains(path, "/rooms/unique/entrance") ||
            ZoneGuide.Shared.IsKnownAreaName(name) || ContainsAny(name, ExitAliases) ||
            ContainsAny(name, TransitionTerms))
            return TargetCategory.Transition;

        if (target.IsUniqueBoss || ContainsAny(name, BossTerms) || Contains(path, "boss") || Contains(path, "arena"))
            return TargetCategory.Boss;
        if (ContainsAny(name, RewardTerms) || (target.IsCommunity && target.IsChest)) return TargetCategory.Reward;
        if (ContainsAny(name, MechanicTerms) || ContainsAny(path, MechanicTerms))
            return TargetCategory.Mechanic;
        if (ContainsAny(name, TransitionTerms) || ContainsAny(path, TransitionTerms)) return TargetCategory.Transition;
        return target.IsCommunity ? TargetCategory.Mechanic : TargetCategory.None;
    }

    public static bool ShouldAutoSelect(NavTarget target, AutoRadarSettings? settings)
    {
        if (settings is null || !target.AutoEligible) return false;
        if (settings.RitualGrind && IsRitualGrindTarget(target)) return true;
        if (!settings.Enabled) return false;
        return Classify(target) switch
        {
            TargetCategory.Waypoint => settings.Waypoints,
            TargetCategory.Checkpoint => settings.Checkpoints,
            TargetCategory.Boss => settings.Bosses || (settings.Rewards && ContainsAny(Label(target), RewardTerms)),
            TargetCategory.Reward => settings.Rewards,
            TargetCategory.Mechanic => settings.Mechanics,
            TargetCategory.Transition => settings.Transitions,
            _ => false,
        };
    }

    // Marker matching is more specific than category filtering: two nearby mechanics must not be
    // treated as the same objective just because both are classified as mechanics.
    public static bool SameObjective(NavTarget tile, NavTarget entity)
    {
        if (tile.IsEntity || !entity.IsEntity || tile.UserDefined) return false;
        var category = Classify(tile);
        var other = Classify(entity);
        var tileName = BaseLabel(Label(tile));
        var entityName = BaseLabel(Label(entity));
        if (tileName.Length > 0 && tileName.Equals(entityName, StringComparison.OrdinalIgnoreCase) &&
            (category == other || tile.IsCommunity && entity.IsCommunity)) return true;
        if (category != other) return false;
        if (category is TargetCategory.Waypoint or TargetCategory.Checkpoint) return true;
        if (category == TargetCategory.Boss)
            return tileName.Equals("Boss Room", StringComparison.OrdinalIgnoreCase) ||
                tileName.Equals("Boss Arena", StringComparison.OrdinalIgnoreCase) ||
                SameBossName(tileName, entityName);
        if (category == TargetCategory.Transition)
            return entity.IsTransitionEntity && (GenericTransition(tileName) || GenericTransition(entityName));
        return false;
    }

    public static string? TryGetShadowingEntityId(NavTarget tile, IReadOnlyList<NavTarget> targets, float maxDistance = 45f)
    {
        if (tile.IsEntity || tile.UserDefined) return null;
        string? best = null;
        var bestDistance = maxDistance * maxDistance;
        foreach (var candidate in targets)
        {
            if (!candidate.IsEntity) continue;
            var distance = NumVec2.DistanceSquared(tile.Grid, candidate.Grid);
            if (distance > bestDistance || !SameObjective(tile, candidate)) continue;
            if (best != null && distance == bestDistance && string.CompareOrdinal(candidate.Id, best) >= 0) continue;
            best = candidate.Id;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>Completed exits remain destinations; matching defeated bosses and opened/consumed rewards retire the marker.</summary>
    public static bool MatchesCompletion(NavTarget tile, NavTarget completed)
    {
        var category = Classify(tile);
        if (category is TargetCategory.None or TargetCategory.Transition || !SameObjective(tile, completed)) return false;
        if (category != TargetCategory.Boss) return true;
        // Generic room/arena markers retire only through a known live-boss alias with an explicit
        // boss entity path (CampaignNavigationState); names must match exactly or by short boss name,
        // so an unrelated unique nearby cannot retire the encounter.
        var tileName = BaseLabel(Label(tile));
        return !tileName.Equals("Boss Room", StringComparison.OrdinalIgnoreCase) &&
            !tileName.Equals("Boss Arena", StringComparison.OrdinalIgnoreCase);
    }

    // Generic unnamed room/arena markers have no boss name to match. Require a unique boss or the
    // boss-room minimap marker plus an explicit boss/arena metadata token before retiring by alias.
    public static bool HasBossEntityIdentity(NavTarget target) =>
        target.IsEntity &&
        (target.IsUniqueBoss || Contains(target.MatchKey ?? "", "bossroomminimapicon")) &&
        (Contains(target.MatchKey ?? "", "boss") || Contains(target.MatchKey ?? "", "arena"));

    public static bool IsCompleted(Poe2Live.EntityDot entity) => entity.IconComplete || !entity.IsAlive ||
        (entity.Category == Poe2Live.EntityCategory.Chest && entity.Opened);

    /// <summary>Several identical live boss statues in one arena share the lowest stable entity ID.</summary>
    public static Dictionary<string, string> BossDuplicates(IReadOnlyList<NavTarget> targets)
    {
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        var bosses = targets.Where(t => t.IsUniqueBoss && t.IsEntity)
            .OrderBy(t => uint.TryParse(t.Id.AsSpan(2), out var id) ? id : uint.MaxValue).ToArray();
        var kept = new List<NavTarget>();
        foreach (var boss in bosses)
        {
            var same = kept.FirstOrDefault(t => string.Equals(Label(t), Label(boss), StringComparison.OrdinalIgnoreCase)
                && NumVec2.DistanceSquared(t.Grid, boss.Grid) <= 100f * 100f);
            if (!string.IsNullOrEmpty(same.Id)) aliases[boss.Id] = same.Id;
            else kept.Add(boss);
        }
        return aliases;
    }

    private static string BaseLabel(string name)
    {
        var paren = name.IndexOf('(');
        return (paren >= 0 ? name[..paren] : name).Trim();
    }

    private static bool SameBossName(string tileName, string entityName)
    {
        if (entityName.Length < 5) return false;
        if (tileName.Equals(entityName, StringComparison.OrdinalIgnoreCase)) return true;
        foreach (var prefix in new[] { "Boss - ", "Boss: " })
        {
            if (!tileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            tileName = tileName[prefix.Length..].Trim();
            break;
        }
        if (tileName.Equals(entityName, StringComparison.OrdinalIgnoreCase)) return true;
        var comma = tileName.IndexOf(',');
        return comma > 0 && tileName[..comma].Trim().Equals(entityName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool GenericTransition(string label) =>
        label.Equals("Exit", StringComparison.OrdinalIgnoreCase) || label.Equals("Entrance", StringComparison.OrdinalIgnoreCase) ||
        label.Equals("Transition", StringComparison.OrdinalIgnoreCase) || label.Equals("Area Transition", StringComparison.OrdinalIgnoreCase);

    private static bool Contains(string text, string term) => text.Contains(term, StringComparison.OrdinalIgnoreCase);
    private static bool ContainsAny(string text, string[] terms) => terms.Any(t => Contains(text, t));
}
