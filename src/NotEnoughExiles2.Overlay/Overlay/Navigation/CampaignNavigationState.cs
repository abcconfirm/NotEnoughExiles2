using NotEnoughExiles2.Overlay.Config;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>Per-instance campaign route state. The caller holds the navigation lock for mutations.</summary>
public sealed class CampaignNavigationState
{
    private readonly HashSet<string> _automatic = new(StringComparer.Ordinal);
    private readonly HashSet<string> _categoryAutomatic = new(StringComparer.Ordinal);
    private readonly HashSet<string> _dismissed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _retired = new(StringComparer.Ordinal);
    // Confirmed dead/completed boss entities for this instance, so overlapping static aliases stay
    // retired after the live entity leaves the awake map. The state object is kept per area hash.
    // shortcut: an unobserved death (entity gone before a dead/complete read) leaves the static target active; generic unnamed markers also require an explicit boss entity path; upgrade if a trusted persistent completion marker is validated live.
    private readonly HashSet<string> _completedBosses = new(StringComparer.Ordinal);
    private readonly HashSet<string> _completedMapBosses = new(StringComparer.Ordinal);
    private readonly HashSet<string> _visitedBossRooms = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _knownAliases = new(StringComparer.Ordinal);
    private Dictionary<string, string> _aliases = new(StringComparer.Ordinal);
    private AutoRadarSettings? _lastSettings;
    public bool Suspended { get; private set; }
    public IReadOnlyDictionary<string, string> Aliases => _aliases;

    public List<NavTarget> CleanTargets(IReadOnlyList<NavTarget> candidates, IReadOnlyList<NavTarget> completed, bool enabled,
        bool deduplicateBosses = true)
    {
        _aliases = enabled && deduplicateBosses ? AutoRadarMatcher.BossDuplicates(candidates) : new(StringComparer.Ordinal);
        if (!enabled) return candidates.ToList();
        foreach (var entity in completed)
            if (entity.IsEntity && AutoRadarMatcher.Classify(entity) == AutoRadarMatcher.TargetCategory.Boss)
            {
                _completedBosses.Add(entity.Id);
                if (AutoRadarMatcher.HasBossEntityIdentity(entity)) _completedMapBosses.Add(entity.Id);
            }
        var active = candidates.Where(t => t.IsEntity && !_aliases.ContainsKey(t.Id)).ToArray();
        foreach (var tile in candidates)
        {
            if (tile.IsEntity || tile.UserDefined || _retired.Contains(tile.Id)) continue;
            var distance = AutoRadarMatcher.Classify(tile) == AutoRadarMatcher.TargetCategory.Boss ? 65f : 45f;
            var shadow = AutoRadarMatcher.TryGetShadowingEntityId(tile, active, distance);
            if (shadow != null) _aliases[tile.Id] = shadow;
            else if (IsCompletedBossAlias(tile.Id) || completed.Any(e => NumVec2.DistanceSquared(tile.Grid, e.Grid) <= distance * distance &&
                AutoRadarMatcher.MatchesCompletion(tile, e))) _retired.Add(tile.Id);
        }
        foreach (var (from, to) in _aliases)
        {
            if (_knownAliases.Count < 4096 || _knownAliases.ContainsKey(from)) _knownAliases[from] = to;
            if (_dismissed.Contains(from) || _dismissed.Contains(to)) { _dismissed.Add(from); _dismissed.Add(to); }
        }
        return candidates.Where(t => (t.UserDefined || !_retired.Contains(t.Id)) && !_aliases.ContainsKey(t.Id)).ToList();
    }

    // Exact IDs only: completing one duplicate/multi-boss entity never marks another live entity complete.
    private bool IsCompletedBoss(string entityId) =>
        _completedBosses.Count > 0 && _completedBosses.Contains(entityId);

    private bool IsCompletedBossAlias(string tileId) =>
        _knownAliases.TryGetValue(tileId, out var target) && _completedMapBosses.Contains(target);

    /// <summary>True once the player stood in this static boss room during this instance.</summary>
    public bool IsVisitedBossRoom(string id) => _visitedBossRooms.Contains(id);

    public string ActiveId(string id) => _aliases.TryGetValue(id, out var alias) ? alias : id;

    /// <summary>Move selected routes between equivalent static and live targets, preserving the user's slot and choice.</summary>
    public void Reconcile(List<string> selected, IReadOnlyList<NavTarget> targets, ISet<uint> completedIds, bool clean)
    {
        var available = targets.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < selected.Count;)
        {
            var id = selected[i];
            var replacement = clean ? ActiveId(id) : id;
            var completedEntity = replacement.StartsWith("e:", StringComparison.Ordinal) &&
                uint.TryParse(replacement.AsSpan(2), out var completedId) &&
                (completedIds.Contains(completedId) || IsCompletedBoss(replacement));
            if ((clean && IsCompletedBossAlias(replacement)) || completedEntity)
            {
                selected.RemoveAt(i);
                _dismissed.Add(replacement);
                continue;
            }
            if (clean && replacement == id && !available.Contains(id))
            {
                // A live entity can leave the awake list. Its known static fallback is still useful
                // unless that entity or alias is a completed boss encounter.
                var fallback = _knownAliases.FirstOrDefault(kv => kv.Value == id && available.Contains(kv.Key) &&
                    !IsCompletedBossAlias(kv.Key));
                if (!string.IsNullOrEmpty(fallback.Key)) replacement = fallback.Key;
            }
            if (clean && _retired.Contains(replacement) && !available.Contains(replacement))
            {
                selected.RemoveAt(i);
                _dismissed.Add(replacement);
                continue;
            }
            if (replacement != id)
            {
                var auto = _automatic.Remove(id);
                var category = _categoryAutomatic.Remove(id);
                if (selected.Contains(replacement))
                {
                    // If either of the duplicate selections was manual, retain that status.
                    if (!auto) { _automatic.Remove(replacement); _categoryAutomatic.Remove(replacement); }
                    selected.RemoveAt(i);
                    continue;
                }
                selected[i] = replacement;
                if (auto) _automatic.Add(replacement);
                if (category) _categoryAutomatic.Add(replacement);
            }
            i++;
        }
        _automatic.IntersectWith(selected);
        _categoryAutomatic.IntersectWith(selected);
    }

    public void Sync(List<string> selected, IReadOnlyList<NavTarget> targets, AutoRadarSettings settings,
        NumVec2 player, int cap, Func<NavTarget, bool> exclude)
    {
        if (_lastSettings != null && _lastSettings != settings)
        {
            if ((!_lastSettings.Enabled && settings.Enabled) || (!_lastSettings.RitualGrind && settings.RitualGrind))
                _dismissed.Clear();
            Suspended = false;
        }
        _lastSettings = settings;
        if (!settings.Enabled && !settings.RitualGrind)
        {
            selected.RemoveAll(id => _categoryAutomatic.Contains(id));
            _categoryAutomatic.Clear();
            _automatic.IntersectWith(selected);
            return;
        }
        var desired = targets.Where(t => AutoRadarMatcher.ShouldAutoSelect(t, settings)).ToArray();
        var desiredIds = desired.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        selected.RemoveAll(id => _automatic.Contains(id) && !desiredIds.Contains(id));
        _automatic.IntersectWith(selected);
        _categoryAutomatic.IntersectWith(selected);

        List<string>? grindOrder = null;
        if (settings.RitualGrind)
        {
            const float reached = 40f;   // inside the arena; a live boss there is its own target and stays first
            foreach (var t in desired)
                if (!t.IsEntity && AutoRadarMatcher.IsRitualGrindTarget(t) &&
                    NumVec2.DistanceSquared(t.Grid, player) <= reached * reached) _visitedBossRooms.Add(t.Id);
            grindOrder = RitualGrindPlanner.Order(player,
                desired.Select(t => t with { Visited = IsVisitedBossRoom(t.Id) }).ToArray());
            // Keep already-selected automatic grind targets in planned visit order (manual routes untouched).
            var grindIds = desired.Where(AutoRadarMatcher.IsRitualGrindTarget).Select(t => t.Id)
                .ToHashSet(StringComparer.Ordinal);
            var slots = new List<int>();
            for (var i = 0; i < selected.Count; i++)
                if (_automatic.Contains(selected[i]) && grindIds.Contains(selected[i])) slots.Add(i);
            if (slots.Count > 1)
            {
                var selectedSet = selected.ToHashSet(StringComparer.Ordinal);
                var planned = new List<string>(slots.Count);
                foreach (var id in grindOrder)
                    if (selectedSet.Contains(id)) planned.Add(id);
                foreach (var slot in slots)
                    if (!planned.Contains(selected[slot])) planned.Add(selected[slot]);
                for (var i = 0; i < slots.Count; i++) selected[slots[i]] = planned[i];
            }
        }

        if (Suspended || selected.Count >= cap) return;
        IEnumerable<NavTarget> ordered;
        if (grindOrder != null)
        {
            var grindById = new Dictionary<string, NavTarget>(StringComparer.Ordinal);
            foreach (var target in desired)
                if (AutoRadarMatcher.IsRitualGrindTarget(target)) grindById.TryAdd(target.Id, target);
            ordered = grindOrder.Where(grindById.ContainsKey).Select(id => grindById[id])
                .Concat(desired.Where(t => !AutoRadarMatcher.IsRitualGrindTarget(t))
                    .OrderBy(t => NumVec2.DistanceSquared(t.Grid, player)).ThenBy(t => t.Id, StringComparer.Ordinal));
        }
        else
            ordered = desired.OrderBy(t => NumVec2.DistanceSquared(t.Grid, player)).ThenBy(t => t.Id, StringComparer.Ordinal);
        foreach (var target in ordered)
        {
            if (selected.Count >= cap) break;
            if (exclude(target) || _dismissed.Contains(target.Id) || selected.Contains(target.Id)) continue;
            selected.Add(target.Id);
            MarkAutomatic(target.Id, category: true);
        }
    }

    public void MarkAutomatic(string id, bool category)
    {
        _automatic.Add(id);
        if (category) _categoryAutomatic.Add(id);
    }

    public bool CanAutoSelect(string id) => !Suspended && !_dismissed.Contains(id);

    public void MarkManual(string id)
    {
        _automatic.Remove(id);
        _categoryAutomatic.Remove(id);
        _dismissed.Remove(id);
        foreach (var (from, to) in _knownAliases)
        {
            if (from == id) _dismissed.Remove(to);
            if (to == id) _dismissed.Remove(from);
        }
    }

    public void Dismiss(string id)
    {
        _automatic.Remove(id);
        _categoryAutomatic.Remove(id);
        _dismissed.Add(id);
        foreach (var (from, to) in _knownAliases)
        {
            if (from == id) _dismissed.Add(to);
            if (to == id) _dismissed.Add(from);
        }
    }

    public void ClearAutomatic()
    {
        _automatic.Clear();
        _categoryAutomatic.Clear();
        Suspended = true;
    }
}
