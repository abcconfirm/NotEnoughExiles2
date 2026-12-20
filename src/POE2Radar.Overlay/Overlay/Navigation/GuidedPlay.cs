using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using NumVec2 = System.Numerics.Vector2;

namespace POE2Radar.Overlay.Navigation;

public enum GuidancePromptKind { Completion, Approach }

/// <summary>A short-lived, immutable overlay prompt published from the world snapshot.</summary>
public sealed record GuidancePrompt(GuidancePromptKind Kind, string Text, long ExpiresAtMs);

/// <summary>
/// Pure Guided Play state. Consumes existing world observations only (ritual markers, validated
/// nav targets, selected route order, panel/focus state) and never touches the game or selection.
/// </summary>
public sealed class GuidedPlay
{
    public const string CompletionBaseText = "Ritual complete";
    public const string CompletionNextAltarText = "Ritual complete · Next altar marked";
    public const string CompletionRoutePrefix = "Ritual complete · Follow the route to ";
    public const string ApproachText = "Ritual altar nearby";
    public const long CompletionDurationMs = 4000;
    public const long ApproachDurationMs = 2500;
    public const long PendingRouteWaitMs = 800;
    public const float ApproachInnerGrid = 26f;
    public const float ApproachOuterGrid = 50f;

    public readonly record struct RitualMarker(uint Id, NumVec2 Grid, bool IconComplete);

    private uint _areaHash;
    private bool _initialized;
    private bool _completionCueWasOn;
    private bool _approachCueWasOn;

    private bool _completionInitialized;
    private readonly HashSet<NumVec2> _incompleteGrids = new();
    private readonly HashSet<NumVec2> _completedGrids = new();

    private GuidancePrompt? _prompt;
    private bool _completionActive;
    private bool _completionResolved;
    private bool _completionPending;
    private long _pendingUntilMs;
    private NumVec2 _completedGrid;
    private readonly HashSet<uint> _completedMarkerIds = new();

    private readonly HashSet<NumVec2> _approachTracked = new();
    private readonly HashSet<NumVec2> _approachDisarmed = new();

    /// <summary>Ritual altar markers from the raw entity list before display/navigation filtering.</summary>
    public static List<RitualMarker> CollectMarkers(IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        var markers = new List<RitualMarker>();
        for (var i = 0; i < entities.Count; i++)
        {
            var entity = entities[i];
            if (AutoRadarMatcher.IsRitualAltarMetadata(entity.Metadata))
                markers.Add(new RitualMarker(entity.Id, entity.Grid, entity.IconComplete));
        }
        return markers;
    }

    /// <summary>Hide while PoE2 is inactive, the Atlas is open, or any panel/shop is open.</summary>
    public static bool IsSuppressed(bool focused, bool atlasOpen, GamePanelKind openPanels,
        bool ritualRewardsOpen = false, bool runeforgeOpen = false, bool currencyExchangeOpen = false) =>
        !focused || atlasOpen || openPanels != GamePanelKind.None ||
        ritualRewardsOpen || runeforgeOpen || currencyExchangeOpen;

    public void Reset()
    {
        _areaHash = 0;
        _initialized = false;
        ClearState();
    }

    public GuidancePrompt? Update(uint areaHash, long nowMs, GuidanceSettings? settings, bool suppressed,
        NumVec2 playerGrid, IReadOnlyList<RitualMarker> markers, IReadOnlyList<NavTarget> validTargets,
        IReadOnlyList<string>? routeOrder, IReadOnlyList<string>? selectedOrder)
    {
        if (settings is null || !settings.Enabled)
        {
            Reset();
            return null;
        }
        if (suppressed)
        {
            // Clear and require a fresh baseline, so closing a panel or returning focus cannot replay a prompt.
            _initialized = false;
            ClearState();
            return null;
        }
        if (!_initialized || areaHash != _areaHash)
        {
            ClearState();
            _areaHash = areaHash;
            _initialized = true;
        }

        if (_prompt is not null && nowMs >= _prompt.ExpiresAtMs)
        {
            if (_prompt.Kind == GuidancePromptKind.Completion)
            {
                _completionActive = false;
                _completionResolved = false;
                _completionPending = false;
            }
            _prompt = null;
        }

        if (!settings.RitualCompletion)
            ClearCompletion();
        else
        {
            if (!_completionCueWasOn)
            {
                _completionInitialized = false;
                _incompleteGrids.Clear();
                _completedGrids.Clear();
                _completionCueWasOn = true;
            }
            UpdateCompletion(nowMs, playerGrid, markers, validTargets, routeOrder);
        }

        if (!settings.RitualApproach)
            ClearApproach();
        else if (!_approachCueWasOn)
        {
            _approachTracked.Clear();
            _approachDisarmed.Clear();
            _approachCueWasOn = true;
        }

        var completionShown = _completionActive && _prompt is { Kind: GuidancePromptKind.Completion };
        if (completionShown)
            AdvanceCompletion(nowMs, markers, validTargets, routeOrder);

        if (settings.RitualApproach)
            UpdateApproach(nowMs, playerGrid, markers, validTargets, routeOrder, selectedOrder,
                allowFire: !completionShown && _prompt is null);

        return _prompt;
    }

    private void ClearState()
    {
        _completionCueWasOn = false;
        _approachCueWasOn = false;
        _completionInitialized = false;
        _incompleteGrids.Clear();
        _completedGrids.Clear();
        _completedMarkerIds.Clear();
        _approachTracked.Clear();
        _approachDisarmed.Clear();
        _prompt = null;
        _completionActive = false;
        _completionResolved = false;
        _completionPending = false;
        _pendingUntilMs = 0;
        _completedGrid = default;
    }

    private void ClearCompletion()
    {
        _completionCueWasOn = false;
        _completionInitialized = false;
        _incompleteGrids.Clear();
        _completedGrids.Clear();
        _completedMarkerIds.Clear();
        _completionActive = false;
        _completionResolved = false;
        _completionPending = false;
        if (_prompt is { Kind: GuidancePromptKind.Completion }) _prompt = null;
    }

    private void ClearApproach()
    {
        _approachCueWasOn = false;
        _approachTracked.Clear();
        _approachDisarmed.Clear();
        if (_prompt is { Kind: GuidancePromptKind.Approach }) _prompt = null;
    }

    private void UpdateCompletion(long nowMs, NumVec2 player, IReadOnlyList<RitualMarker> markers,
        IReadOnlyList<NavTarget> validTargets, IReadOnlyList<string>? routeOrder)
    {
        var states = new Dictionary<NumVec2, int>(markers.Count);
        foreach (var marker in markers)
        {
            states.TryGetValue(marker.Grid, out var state);
            states[marker.Grid] = state | (marker.IconComplete ? 2 : 1);
        }

        if (!_completionInitialized)
        {
            // Baseline: existing completed markers (including duplicate markers at one grid) never alert.
            foreach (var (grid, state) in states)
            {
                if ((state & 2) != 0) _completedGrids.Add(grid);
                else _incompleteGrids.Add(grid);
            }
            _completionInitialized = true;
            return;
        }

        var justCompleted = new List<NumVec2>();
        foreach (var (grid, state) in states)
        {
            if ((state & 2) == 0 || _completedGrids.Contains(grid)) continue;
            if (_incompleteGrids.Remove(grid)) justCompleted.Add(grid);
            else _completedGrids.Add(grid); // completed without ever being observed unfinished
        }
        foreach (var (grid, state) in states)
            if ((state & 1) != 0 && !_completedGrids.Contains(grid)) _incompleteGrids.Add(grid);

        if (justCompleted.Count == 0) return;
        foreach (var grid in justCompleted) _completedGrids.Add(grid); // one alert per area/grid
        if (_completionActive) return; // single message; never spam or queue stale completions

        var chosen = justCompleted[0];
        var bestDistance = NumVec2.DistanceSquared(player, chosen);
        for (var i = 1; i < justCompleted.Count; i++)
        {
            var candidate = justCompleted[i];
            var distance = NumVec2.DistanceSquared(player, candidate);
            if (distance < bestDistance ||
                (distance == bestDistance && (candidate.X < chosen.X ||
                    (candidate.X == chosen.X && candidate.Y < chosen.Y))))
            {
                chosen = candidate;
                bestDistance = distance;
            }
        }
        StartCompletion(nowMs, chosen, markers, validTargets, routeOrder);
    }

    private void StartCompletion(long nowMs, NumVec2 completedGrid, IReadOnlyList<RitualMarker> markers,
        IReadOnlyList<NavTarget> validTargets, IReadOnlyList<string>? routeOrder)
    {
        _completionActive = true;
        _completedGrid = completedGrid;
        _completedMarkerIds.Clear();
        foreach (var marker in markers)
            if (SameGrid(marker.Grid, completedGrid)) _completedMarkerIds.Add(marker.Id);

        var expiresAt = nowMs + CompletionDurationMs;
        if (TryResolveNextTarget(completedGrid, _completedMarkerIds, validTargets, routeOrder, out var target))
        {
            _completionResolved = true;
            _completionPending = false;
            _prompt = new GuidancePrompt(GuidancePromptKind.Completion, RouteText(target), expiresAt);
        }
        else if (HasPendingRouteCandidate(completedGrid, _completedMarkerIds, validTargets, routeOrder))
        {
            _completionResolved = false;
            _completionPending = true;
            _pendingUntilMs = nowMs + PendingRouteWaitMs;
            _prompt = new GuidancePrompt(GuidancePromptKind.Completion, CompletionBaseText, expiresAt);
        }
        else
        {
            _completionResolved = false;
            _completionPending = false;
            _prompt = new GuidancePrompt(GuidancePromptKind.Completion,
                SettledText(completedGrid, validTargets, markers), expiresAt);
        }
    }

    private void AdvanceCompletion(long nowMs, IReadOnlyList<RitualMarker> markers,
        IReadOnlyList<NavTarget> validTargets, IReadOnlyList<string>? routeOrder)
    {
        if (_prompt is not { Kind: GuidancePromptKind.Completion } prompt) return;
        if (_completionResolved || !_completionPending) return;

        if (TryResolveNextTarget(_completedGrid, _completedMarkerIds, validTargets, routeOrder, out var target))
        {
            _completionResolved = true;
            _completionPending = false;
            _prompt = prompt with { Text = RouteText(target) };
        }
        else if (nowMs >= _pendingUntilMs)
        {
            _completionPending = false;
            _prompt = prompt with { Text = SettledText(_completedGrid, validTargets, markers) };
        }
    }

    private static bool TryResolveNextTarget(NumVec2 completedGrid, HashSet<uint> completedMarkerIds,
        IReadOnlyList<NavTarget> validTargets, IReadOnlyList<string>? routeOrder, out NavTarget target)
    {
        target = default;
        if (routeOrder is null || routeOrder.Count == 0) return false;
        foreach (var id in routeOrder)
        {
            if (string.IsNullOrEmpty(id)) continue;
            if (TryEntityId(id, out var entityId) && completedMarkerIds.Contains(entityId)) continue;
            NavTarget? found = null;
            foreach (var candidate in validTargets)
                if (candidate.Id == id) { found = candidate; break; }
            if (found is not { } next || SameGrid(next.Grid, completedGrid)) continue;
            if (next.IsEntity && TryEntityId(next.Id, out var nextId) && completedMarkerIds.Contains(nextId)) continue;
            target = next;
            return true;
        }
        return false;
    }

    private static bool HasPendingRouteCandidate(NumVec2 completedGrid, HashSet<uint> completedMarkerIds,
        IReadOnlyList<NavTarget> validTargets, IReadOnlyList<string>? routeOrder)
    {
        if (routeOrder is null) return false;
        foreach (var id in routeOrder)
        {
            if (string.IsNullOrEmpty(id)) continue;
            if (TryEntityId(id, out var entityId) && completedMarkerIds.Contains(entityId)) continue;
            var present = false;
            foreach (var candidate in validTargets)
            {
                if (candidate.Id != id) continue;
                present = true;
                break;
            }
            if (present) continue; // present at the completed grid was already skipped as answered
            return true;           // selected/tour target not validated yet: bounded pending wait
        }
        return false;
    }

    private static string SettledText(NumVec2 completedGrid, IReadOnlyList<NavTarget> validTargets,
        IReadOnlyList<RitualMarker> markers)
    {
        foreach (var target in validTargets)
        {
            if (!AutoRadarMatcher.IsRitualAltar(target) || SameGrid(target.Grid, completedGrid)) continue;
            var hasIncomplete = false;
            var hasComplete = false;
            foreach (var marker in markers)
            {
                if (!SameGrid(marker.Grid, target.Grid)) continue;
                if (marker.IconComplete) hasComplete = true;
                else hasIncomplete = true;
            }
            if (hasIncomplete && !hasComplete) return CompletionNextAltarText;
        }
        return CompletionBaseText;
    }

    private static string RouteText(NavTarget target)
    {
        if (AutoRadarMatcher.IsRitualAltar(target)) return CompletionRoutePrefix + "the next altar";
        var name = target.Name?.Trim() ?? "";
        if (name.Length == 0 ||
            name.Equals("Boss Room", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Boss Arena", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("(entity)", StringComparison.OrdinalIgnoreCase))
            return CompletionRoutePrefix + "the marked target";
        if (name.Length > 30) name = name[..30].TrimEnd();
        return CompletionRoutePrefix + name;
    }

    private void UpdateApproach(long nowMs, NumVec2 player, IReadOnlyList<RitualMarker> markers,
        IReadOnlyList<NavTarget> validTargets, IReadOnlyList<string>? routeOrder,
        IReadOnlyList<string>? selectedOrder, bool allowFire)
    {
        var targetsById = new Dictionary<string, NavTarget>(StringComparer.Ordinal);
        foreach (var target in validTargets)
            if (!targetsById.ContainsKey(target.Id)) targetsById[target.Id] = target;

        var incomplete = new HashSet<NumVec2>();
        var complete = new HashSet<NumVec2>();
        foreach (var marker in markers)
            (marker.IconComplete ? complete : incomplete).Add(marker.Grid);

        var tracked = new Dictionary<NumVec2, float>();
        void Consider(string? id)
        {
            if (string.IsNullOrEmpty(id) || !targetsById.TryGetValue(id, out var target)) return;
            if (!AutoRadarMatcher.IsRitualAltar(target)) return;
            if (complete.Contains(target.Grid) || !incomplete.Contains(target.Grid) ||
                _completedGrids.Contains(target.Grid)) return;
            if (!tracked.ContainsKey(target.Grid))
                tracked[target.Grid] = NumVec2.Distance(player, target.Grid);
        }
        if (routeOrder is not null) foreach (var id in routeOrder) Consider(id);
        if (selectedOrder is not null) foreach (var id in selectedOrder) Consider(id);

        foreach (var (grid, distance) in tracked)
        {
            if (!_approachTracked.Contains(grid))
            {
                _approachTracked.Add(grid);
                if (distance <= ApproachInnerGrid) _approachDisarmed.Add(grid);
                else _approachDisarmed.Remove(grid);
            }
            if (distance >= ApproachOuterGrid) _approachDisarmed.Remove(grid);
        }
        _approachTracked.RemoveWhere(grid => !tracked.ContainsKey(grid));
        _approachDisarmed.RemoveWhere(grid => !_approachTracked.Contains(grid));

        var promptBusy = _prompt is not null;
        NumVec2? fireGrid = null;
        var bestDistance = float.MaxValue;
        foreach (var (grid, distance) in tracked)
        {
            if (distance > ApproachInnerGrid) continue;
            if (_approachDisarmed.Contains(grid)) continue;
            if (!allowFire || promptBusy)
            {
                // Consume silently while another prompt owns the screen; no chained cue after it expires.
                _approachDisarmed.Add(grid);
                continue;
            }
            if (distance < bestDistance ||
                (distance == bestDistance && fireGrid is { } best &&
                    (grid.X < best.X || (grid.X == best.X && grid.Y < best.Y))))
            {
                bestDistance = distance;
                fireGrid = grid;
            }
        }
        if (fireGrid is not { } fire) return;
        foreach (var (grid, distance) in tracked)
            if (distance <= ApproachInnerGrid) _approachDisarmed.Add(grid);
        _prompt = new GuidancePrompt(GuidancePromptKind.Approach, ApproachText, nowMs + ApproachDurationMs);
    }

    private static bool SameGrid(NumVec2 a, NumVec2 b) => NumVec2.DistanceSquared(a, b) < 0.0001f;

    private static bool TryEntityId(string id, out uint entityId)
    {
        entityId = 0;
        return id.StartsWith("e:", StringComparison.Ordinal) &&
               uint.TryParse(id.AsSpan(2), out entityId);
    }
}
