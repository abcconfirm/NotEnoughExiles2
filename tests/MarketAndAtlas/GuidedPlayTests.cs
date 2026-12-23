#nullable enable
using System.Text.Json;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Navigation;
using Vector2 = System.Numerics.Vector2;

internal static class GuidedPlayTests
{
    private const string AltarMeta = "Metadata/Terrain/Leagues/Ritual/RitualRuneObject";
    private const string InteractableMeta = "Metadata/Terrain/Leagues/Ritual/RitualRuneInteractable";

    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private static GuidanceSettings On(bool completion = true, bool approach = true) =>
        new() { Enabled = true, RitualCompletion = completion, RitualApproach = approach };

    private static GuidedPlay.RitualMarker Mark(uint id, Vector2 grid, bool complete = false) =>
        new(id, grid, complete);

    private static NavTarget Altar(string id, Vector2 grid, string meta = AltarMeta) =>
        new(id, "Ritual Altar", grid, meta, true);

    private static NavTarget Boss(string id, Vector2 grid, string name = "Test Boss") =>
        new(id, name, grid, "Metadata/Monsters/Boss", true, IsUniqueBoss: true);

    private static NavTarget Exit(string id, Vector2 grid, string name = "Test Exit") =>
        new(id, name, grid, "Metadata/Terrain/AreaTransitions/exit.tdt", false);

    private static GuidancePrompt? Tick(GuidedPlay play, uint area, long now, GuidanceSettings settings, bool suppressed,
        Vector2 player, IReadOnlyList<GuidedPlay.RitualMarker> markers, IReadOnlyList<NavTarget>? targets = null,
        IReadOnlyList<string>? route = null, IReadOnlyList<string>? selected = null) =>
        play.Update(area, now, settings, suppressed, player, markers,
            targets ?? Array.Empty<NavTarget>(), route, selected);

    public static void Run()
    {
        SettingsAndMarkerChecks();
        CompletionTransitionTimingAndDuplicates();
        AlreadyCompleteDisappearReturnAndAreaChecks();
        RouteResolutionNoRoutePendingAndValidation();
        ApproachCueHysteresisAndPriority();
        ToggleAndSuppressionChecks();
    }

    private static void SettingsAndMarkerChecks()
    {
        var defaults = new GuidanceSettings();
        Check(!defaults.Enabled && defaults.RitualCompletion && defaults.RitualApproach,
            "Guided Play master switch defaults off; individual prompts default on");
        Check(!new RadarSettings().Guidance.Enabled, "Radar settings carry Guided Play off by default");
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var json = JsonSerializer.Serialize(new GuidanceSettings { Enabled = true, RitualCompletion = false }, opts);
        var roundTrip = JsonSerializer.Deserialize<GuidanceSettings>(json, opts)!;
        Check(roundTrip.Enabled && !roundTrip.RitualCompletion && roundTrip.RitualApproach,
            "Guidance settings survive JSON save/load shape");
        var parsedEmpty = JsonSerializer.Deserialize<GuidanceSettings>("{}", opts)!;
        Check(!parsedEmpty.Enabled && parsedEmpty.RitualCompletion && parsedEmpty.RitualApproach,
            "Missing guidance fields default to off/master and prompt defaults");

        var grid = new Vector2(15, 20);
        var raw = new List<Poe2Live.EntityDot>
        {
            new(10, 0, grid, default, Poe2Live.EntityCategory.Other, AltarMeta, 0, 0, false, 0, Poe2Live.Rarity.NonMonster, false),
            new(11, 0, grid, default, Poe2Live.EntityCategory.Other, InteractableMeta, 0, 0, true, 0, Poe2Live.Rarity.NonMonster, false, IconComplete: true),
            new(12, 0, grid, default, Poe2Live.EntityCategory.Other, "Metadata/Terrain/Leagues/Ritual/RitualRuneLight", 0, 0, false, 0, Poe2Live.Rarity.NonMonster, false),
            new(13, 0, grid, default, Poe2Live.EntityCategory.Monster, "Metadata/Monsters/LeagueRitual/RitualRuneMonster", 0, 0, false, 0, Poe2Live.Rarity.Normal, false),
        };
        var markers = GuidedPlay.CollectMarkers(raw);
        Check(markers.Count == 2 && markers[0].Id == 10 && !markers[0].IconComplete &&
              markers[1].Id == 11 && markers[1].IconComplete,
            "Raw altar markers include duplicate markers and completion, excluding lights and league monsters");
        var deadMarker = GuidedPlay.CollectMarkers(
        [
            new Poe2Live.EntityDot(15, 0, grid, default, Poe2Live.EntityCategory.Monster, AltarMeta,
                0, 100, false, 0, Poe2Live.Rarity.Unique, false, IconComplete: false),
        ]);
        Check(deadMarker.Count == 1 && !deadMarker[0].IconComplete,
            "Death/zero-HP state alone is not a ritual completion signal");
    }

    private static void CompletionTransitionTimingAndDuplicates()
    {
        var play = new GuidedPlay();
        var grid = new Vector2(40, 40);
        var settings = On();

        Check(Tick(play, 7, 1000, settings, false, default, [Mark(10, grid)]) is null,
            "Baseline unfinished altar stays quiet");
        Check(Tick(play, 7, 1050, settings, false, grid, [Mark(10, grid)]) is null,
            "Standing on an unfinished altar (proximity alone) never fires completion");
        var prompt = Tick(play, 7, 1100, settings, false, default, [Mark(10, grid, true)]);
        Check(prompt is { Kind: GuidancePromptKind.Completion } &&
              prompt.Text == GuidedPlay.CompletionBaseText &&
              prompt.ExpiresAtMs == 1100 + GuidedPlay.CompletionDurationMs,
            "Unfinished to IconComplete fires one factual completion prompt");
        var persist = Tick(play, 7, 1500, settings, false, default, [Mark(10, grid, true)]);
        Check(persist == prompt, "Prompt persists until its short expiry without changing expiry");
        Check(Tick(play, 7, 1100 + GuidedPlay.CompletionDurationMs, settings, false, default, [Mark(10, grid, true)]) is null,
            "Completion prompt expires within a few seconds");
        Check(Tick(play, 7, 1200 + GuidedPlay.CompletionDurationMs, settings, false, default, [Mark(10, grid, true)]) is null,
            "Same area and grid never fires twice");

        // Duplicate markers at one location: one marker completing retires the grid once, no repeat for the other.
        play = new GuidedPlay();
        long t = 2000;
        Check(Tick(play, 8, t, settings, false, default, [Mark(20, grid), Mark(21, grid)]) is null,
            "Duplicate incomplete markers baseline quietly");
        var duplicatePrompt = Tick(play, 8, t + 100, settings, false, default, [Mark(20, grid, true), Mark(21, grid)]);
        Check(duplicatePrompt is { Kind: GuidancePromptKind.Completion }, "Duplicate grid transitions raise one completion");
        var expiry = duplicatePrompt!.ExpiresAtMs;
        Check(Tick(play, 8, t + 200, settings, false, default, [Mark(20, grid, true), Mark(21, grid, true)]) == duplicatePrompt &&
              duplicatePrompt.ExpiresAtMs == expiry,
            "Second duplicate marker completing does not refresh or spam the alert");
        Check(Tick(play, 8, expiry, settings, false, default, [Mark(20, grid, true), Mark(21, grid, true)]) is null &&
              Tick(play, 8, expiry + 100, settings, false, default, [Mark(21, grid, true)]) is null,
            "Completed duplicate grid never replays");

        // Multiple grids completing together: single message, no queued follow-up.
        play = new GuidedPlay();
        var g1 = new Vector2(10, 10);
        var g2 = new Vector2(20, 10);
        Check(Tick(play, 9, 3000, settings, false, default, [Mark(30, g1), Mark(31, g2)]) is null,
            "Two unfinished altars baseline quietly");
        var burst = Tick(play, 9, 3100, settings, false, default, [Mark(30, g1, true), Mark(31, g2, true)]);
        Check(burst is { Kind: GuidancePromptKind.Completion }, "Simultaneous completions show only one prompt");
        Check(Tick(play, 9, 3200, settings, false, default, [Mark(30, g1, true), Mark(31, g2, true)]) == burst,
            "Simultaneous second completion is suppressed rather than queued");
        Check(Tick(play, 9, burst!.ExpiresAtMs, settings, false, default, [Mark(30, g1, true), Mark(31, g2, true)]) is null,
            "Burst completions do not replay after expiry");

        // A real later completion after the prior prompt expires is allowed.
        var g3 = new Vector2(30, 10);
        Check(Tick(play, 9, 3500, settings, false, default, [Mark(30, g1, true), Mark(32, g3)]) is null,
            "Fresh unfinished altar baseline after prior prompt");
        var later = Tick(play, 9, 3600, settings, false, default, [Mark(30, g1, true), Mark(32, g3, true)]);
        Check(later is { Kind: GuidancePromptKind.Completion }, "Later distinct grid completion still fires once");
    }

    private static void AlreadyCompleteDisappearReturnAndAreaChecks()
    {
        var settings = On();
        var grid = new Vector2(50, 50);

        var play = new GuidedPlay();
        Check(Tick(play, 1, 1000, settings, false, default, [Mark(40, grid, true)]) is null,
            "Initial completed marker baseline does not fire");
        Check(Tick(play, 1, 1100, settings, false, default, [Mark(40, grid, true)]) is null &&
              Tick(play, 1, 1200, settings, false, default, [Mark(41, grid, true)]) is null,
            "Already completed location stays quiet including duplicate completed marker");

        // Toggling from disabled to enabled with a completed marker is a fresh baseline, never an alert.
        play = new GuidedPlay();
        Check(Tick(play, 1, 1000, new GuidanceSettings(), false, default, [Mark(40, grid)]) is null,
            "Disabled guidance stays quiet");
        Check(Tick(play, 1, 1100, new GuidanceSettings(), false, default, [Mark(40, grid, true)]) is null,
            "Completions while disabled are ignored");
        Check(Tick(play, 1, 1200, settings, false, default, [Mark(40, grid, true)]) is null,
            "Turning guidance on with an already-completed altar does not fire");
        Check(Tick(play, 1, 1300, settings, false, default, [Mark(40, grid)]) is null &&
              Tick(play, 1, 1400, settings, false, default, [Mark(40, grid, true)]) is null,
            "Previously completed grid stays handled after its marker changes");

        // Disappearance alone is not completion; returning unfinished stays quiet until complete.
        play = new GuidedPlay();
        var t = 2000;
        Check(Tick(play, 2, t, settings, false, default, [Mark(50, grid)]) is null, "Incomplete baseline");
        Check(Tick(play, 2, t + 100, settings, false, default, []) is null, "Disappearance alone never fires");
        Check(Tick(play, 2, t + 200, settings, false, default, []) is null, "Still absent stays quiet");
        Check(Tick(play, 2, t + 300, settings, false, default, [Mark(51, grid)]) is null,
            "Returning unfinished marker does not fire");
        var returnedComplete = Tick(play, 2, t + 400, settings, false, default, [Mark(51, grid, true)]);
        Check(returnedComplete is { Kind: GuidancePromptKind.Completion },
            "Returning completed marker at a previously unfinished grid fires once");
        Check(Tick(play, 2, t + 500, settings, false, default, []) == returnedComplete,
            "Completion prompt remains short-lived even if the completed marker disappears");
        Check(Tick(play, 2, returnedComplete!.ExpiresAtMs, settings, false, default, [Mark(51, grid, true)]) is null &&
              Tick(play, 2, returnedComplete.ExpiresAtMs + 100, settings, false, default, []) is null &&
              Tick(play, 2, returnedComplete.ExpiresAtMs + 200, settings, false, default, [Mark(51, grid, true)]) is null,
            "Completed marker disappearing and returning never fires again");

        // A different grid that appears already complete without earlier observation does not fire.
        play = new GuidedPlay();
        Check(Tick(play, 3, 3000, settings, false, default, []) is null, "Empty area baseline");
        Check(Tick(play, 3, 3100, settings, false, default, [Mark(60, grid, true)]) is null,
            "Delayed completed marker never fires without a previously observed unfinished altar");

        // Area changes clear the tracker; re-entering an area baselines its completed markers.
        play = new GuidedPlay();
        var g1 = new Vector2(10, 10);
        var g2 = new Vector2(80, 80);
        Check(Tick(play, 10, 1000, settings, false, default, [Mark(70, g1)]) is null, "Area 10 baseline unfinished");
        Check(Tick(play, 11, 1100, settings, false, default, [Mark(70, g1, true)]) is null,
            "Completed marker after area change is a fresh baseline, not a stale completion");
        Check(Tick(play, 11, 1200, settings, false, default, [Mark(71, g2)]) is null, "Area 11 new unfinished baseline");
        var area11 = Tick(play, 11, 1300, settings, false, default, [Mark(71, g2, true)]);
        Check(area11 is { Kind: GuidancePromptKind.Completion }, "Completion in new area fires normally");
        Check(Tick(play, 10, 1400, settings, false, default, [Mark(70, g1, true)]) is null,
            "Re-entering area 10 does not replay stale completion");
        play.Reset();
        Check(Tick(play, 11, 1500, settings, false, default, [Mark(71, g2, true)]) is null,
            "Reset/relog baseline never replays completed markers");
    }

    private static void RouteResolutionNoRoutePendingAndValidation()
    {
        var settings = On();
        var completed = new Vector2(20, 20);
        var next = new Vector2(60, 20);

        // No route and no remaining known altar marker: factual prompt only.
        var play = new GuidedPlay();
        Check(Tick(play, 1, 1000, settings, false, default, [Mark(10, completed)]) is null, "Baseline");
        var noRoute = Tick(play, 1, 1100, settings, false, default, [Mark(10, completed, true)]);
        Check(noRoute?.Text == GuidedPlay.CompletionBaseText, "No route and no remaining marker: factual Ritual complete");

        // No route but an actual remaining unfinished altar target is known → Next altar marked.
        play = new GuidedPlay();
        var remainingTargets = new List<NavTarget> { Altar("e:20", next) };
        var remainingMarkers = new List<GuidedPlay.RitualMarker> { Mark(10, completed), Mark(20, next) };
        Check(Tick(play, 1, 1000, settings, false, default, remainingMarkers, remainingTargets) is null, "Baseline");
        var marked = Tick(play, 1, 1100, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], remainingTargets);
        Check(marked?.Text == GuidedPlay.CompletionNextAltarText,
            "No route with a known remaining unfinished altar marker uses Next altar marked");
        Check(marked?.Text != GuidedPlay.CompletionBaseText + " · All rituals complete",
            "Absence of a route never infers all rituals done");

        // Target exists but no actual observed unfinished marker: do not claim next altar is marked.
        play = new GuidedPlay();
        var staleOnly = new List<NavTarget> { Altar("e:21", new Vector2(80, 80)) };
        Check(Tick(play, 1, 1000, settings, false, default, [Mark(10, completed)], staleOnly) is null, "Baseline");
        var stalePrompt = Tick(play, 1, 1100, settings, false, default, [Mark(10, completed, true)], staleOnly);
        Check(stalePrompt?.Text == GuidedPlay.CompletionBaseText,
            "Unobserved remaining target does not claim Next altar marked");

        // Active route: next altar, skipping just-completed entity and same-grid duplicate.
        play = new GuidedPlay();
        var nextAltarTargets = new List<NavTarget>
        {
            Altar("e:10", completed),
            Altar("e:11", completed, InteractableMeta),
            Altar("e:20", next),
        };
        var route = new[] { "e:10", "e:11", "e:20" };
        Check(Tick(play, 2, 1000, settings, false, default, [Mark(10, completed), Mark(20, next)], nextAltarTargets, route, route) is null, "Baseline");
        var nextAltar = Tick(play, 2, 1100, settings, false, default,
            [Mark(10, completed, true), Mark(11, completed, true), Mark(20, next)], nextAltarTargets, route, route);
        Check(nextAltar?.Text == "Ritual complete · Follow the route to the next altar",
            "Route to next unfinished altar is reported and completed altar is never targeted");
        Check(!nextAltar!.Text.Contains("e:10") && !nextAltar.Text.Contains("e:11"),
            "Prompt never directs to just-completed altar IDs");

        var cleared = Tick(play, 2, 1200, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], nextAltarTargets, [], []);
        Check(cleared?.Text == GuidedPlay.CompletionNextAltarText, "Clearing a route drops the follow instruction");

        play = new GuidedPlay();
        Tick(play, 2, 1000, settings, false, default, remainingMarkers, remainingTargets, [], ["e:20"]);
        var waiting = Tick(play, 2, 1100, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], remainingTargets, [], ["e:20"]);
        Check(waiting?.Text == GuidedPlay.CompletionBaseText, "Selection alone is not a drawable route");
        var ready = Tick(play, 2, 1250, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], remainingTargets, ["e:20"], ["e:20"]);
        Check(ready?.Text == GuidedPlay.CompletionRoutePrefix + "the next altar", "Follow when the path is ready");

        // Route with only just-completed altar/duplicate at same grid: never direct to it.
        play = new GuidedPlay();
        var onlyCompleted = new List<NavTarget> { Altar("e:10", completed), Altar("e:11", completed, InteractableMeta) };
        Check(Tick(play, 3, 1000, settings, false, default, [Mark(10, completed), Mark(11, completed)], onlyCompleted, ["e:10", "e:11"], ["e:10"]) is null, "Baseline");
        var onlyCompletedPrompt = Tick(play, 3, 1100, settings, false, default,
            [Mark(10, completed, true), Mark(11, completed)], onlyCompleted, ["e:10", "e:11"], ["e:10"]);
        Check(onlyCompletedPrompt?.Text == GuidedPlay.CompletionBaseText,
            "Completed altar route falls back to factual prompt instead of pointing at the completed grid");

        // Named boss destination.
        play = new GuidedPlay();
        var bossTargets = new List<NavTarget> { Boss("e:30", next, "Test Boss") };
        Check(Tick(play, 4, 1000, settings, false, default, [Mark(10, completed)], bossTargets, ["e:30"]) is null, "Baseline");
        var bossPrompt = Tick(play, 4, 1100, settings, false, default, [Mark(10, completed, true)], bossTargets, ["e:30"]);
        Check(bossPrompt?.Text == "Ritual complete · Follow the route to Test Boss",
            "Named boss next destination includes explicit identity");

        // Other destination.
        play = new GuidedPlay();
        var exitTargets = new List<NavTarget> { Exit("t:exit", next, "Test Exit") };
        Check(Tick(play, 5, 1000, settings, false, default, [Mark(10, completed)], exitTargets, ["t:exit"]) is null, "Baseline");
        var exitPrompt = Tick(play, 5, 1100, settings, false, default, [Mark(10, completed, true)], exitTargets, ["t:exit"]);
        Check(exitPrompt?.Text == "Ritual complete · Follow the route to Test Exit",
            "Other active route destination is named when valid");

        // Invalid first route candidate is skipped in favor of the valid next objective.
        play = new GuidedPlay();
        var pairTargets = new List<NavTarget> { Altar("e:20", next), Boss("e:30", new(90, 90), "Other Boss") };
        Check(Tick(play, 6, 1000, settings, false, default, [Mark(10, completed)], pairTargets, ["e:99", "e:20"]) is null, "Baseline");
        var skipped = Tick(play, 6, 1100, settings, false, default, [Mark(10, completed, true), Mark(20, next)], pairTargets, ["e:99", "e:20"]);
        Check(skipped?.Text == "Ritual complete · Follow the route to the next altar",
            "Unverified route candidate is skipped; first valid current target is used");

        // Pending route allows a short bounded wait and updates in place.
        play = new GuidedPlay();
        var pendingRoute = new[] { "e:20" };
        Check(Tick(play, 7, 1000, settings, false, default, [Mark(10, completed)], [], pendingRoute, pendingRoute) is null, "Baseline");
        var pendingStart = Tick(play, 7, 1100, settings, false, default,
            [Mark(10, completed, true)], [], pendingRoute, pendingRoute);
        Check(pendingStart is { Text: GuidedPlay.CompletionBaseText } &&
              pendingStart.ExpiresAtMs == 1100 + GuidedPlay.CompletionDurationMs,
            "Pending route starts with factual prompt immediately");
        var pendingExpiry = pendingStart!.ExpiresAtMs;
        var stillPending = Tick(play, 7, 1300, settings, false, default,
            [Mark(10, completed, true)], [], pendingRoute, pendingRoute);
        Check(stillPending is { Text: GuidedPlay.CompletionBaseText } && stillPending.ExpiresAtMs == pendingExpiry,
            "Pending route holds factual prompt within bounded wait");
        var updated = Tick(play, 7, 1400, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], [Altar("e:20", next)], pendingRoute, pendingRoute);
        Check(updated is { Text: "Ritual complete · Follow the route to the next altar" } &&
              updated.ExpiresAtMs == pendingExpiry,
            "Route resolving during bounded wait updates prompt text in place");
        Check(Tick(play, 7, pendingExpiry, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], [Altar("e:20", next)], pendingRoute, pendingRoute) is null,
            "Updated prompt keeps original short expiry");

        // Pending route that never resolves settles at the bounded deadline.
        play = new GuidedPlay();
        var pendingMarkers = new List<GuidedPlay.RitualMarker> { Mark(10, completed) };
        Check(Tick(play, 8, 2000, settings, false, default, pendingMarkers, [], pendingRoute) is null, "Baseline");
        var deadlineStart = Tick(play, 8, 2100, settings, false, default, [Mark(10, completed, true), Mark(20, next)], [Altar("e:20", next)], ["e:99"], pendingRoute);
        Check(deadlineStart?.Text == GuidedPlay.CompletionBaseText, "Unresolved pending route starts factual");
        var still = Tick(play, 8, 2100 + GuidedPlay.PendingRouteWaitMs - 1, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], [Altar("e:20", next)], ["e:99"], pendingRoute);
        Check(still?.Text == GuidedPlay.CompletionBaseText, "Pending route waits until bounded deadline");
        var settled = Tick(play, 8, 2100 + GuidedPlay.PendingRouteWaitMs, settings, false, default,
            [Mark(10, completed, true), Mark(20, next)], [Altar("e:20", next)], ["e:99"], pendingRoute);
        Check(settled?.Text == GuidedPlay.CompletionNextAltarText &&
              settled.ExpiresAtMs == deadlineStart!.ExpiresAtMs,
            "Unresolved pending route settles to known remaining marker text at deadline");
    }

    private static void ApproachCueHysteresisAndPriority()
    {
        var settings = On();
        var altar = new Vector2(30, 0);
        var targets = new List<NavTarget> { Altar("e:10", altar) };
        var markers = new List<GuidedPlay.RitualMarker> { Mark(10, altar) };
        var selected = new[] { "e:10" };

        var play = new GuidedPlay();
        // Far baseline then nearby: one-shot cue fires once, never repeats while near, re-arms after leaving outer radius.
        Check(Tick(play, 1, 1000, settings, false, new Vector2(0, 0), markers, targets, selected, selected) is null,
            "Approach baseline far from tracked altar is quiet");
        var approach = Tick(play, 1, 1100, settings, false, new Vector2(10, 0), markers, targets, selected, selected);
        Check(approach is { Kind: GuidancePromptKind.Approach } && approach.Text == GuidedPlay.ApproachText &&
              approach.ExpiresAtMs == 1100 + GuidedPlay.ApproachDurationMs,
            "Approaching tracked unfinished altar fires one-shot Ritual altar nearby cue");
        var persist = Tick(play, 1, 1500, settings, false, new Vector2(10, 0), markers, targets, selected, selected);
        Check(persist == approach, "Approach cue persists while nearby without refreshing");
        Check(Tick(play, 1, approach!.ExpiresAtMs, settings, false, new Vector2(10, 0), markers, targets, selected, selected) is null &&
              Tick(play, 1, approach.ExpiresAtMs + 100, settings, false, new Vector2(10, 0), markers, targets, selected, selected) is null,
            "Staying inside inner radius after expiry does not repeat approach cue");
        Check(Tick(play, 1, approach.ExpiresAtMs + 200, settings, false, new Vector2(-25, 0), markers, targets, selected, selected) is null,
            "Moving beyond outer radius re-arms quietly");
        var again = Tick(play, 1, approach.ExpiresAtMs + 300, settings, false, new Vector2(10, 0), markers, targets, selected, selected);
        Check(again is { Kind: GuidancePromptKind.Approach }, "Re-approaching after hysteresis re-arms the cue");

        // Untracked altar, non-altar target, completed altar and baseline-near do not fire approach cues.
        play = new GuidedPlay();
        Check(Tick(play, 2, 1000, settings, false, new Vector2(10, 0), markers, targets) is null,
            "Tracked route/selection is required for approach cue");
        Check(Tick(play, 2, 1100, settings, false, new Vector2(10, 0), markers, targets) is null,
            "Untracked altar never fires approach cue");
        var bossTargets = new List<NavTarget> { Boss("e:30", altar) };
        Check(Tick(play, 2, 1200, settings, false, new Vector2(10, 0), markers, bossTargets, ["e:30"], ["e:30"]) is null,
            "Non-altar selected target never fires altar cue");
        var completedTargets = new List<NavTarget> { Altar("e:10", altar) };
        var completedMarkers = new List<GuidedPlay.RitualMarker> { Mark(10, altar, true) };
        var approachOnly = On(completion: false);
        play = new GuidedPlay();
        Check(Tick(play, 2, 1300, approachOnly, false, new Vector2(10, 0), completedMarkers, completedTargets, selected, selected) is null,
            "Completed altar never fires approach cue");

        // Toggle on while already near (baseline) must not fire immediately.
        play = new GuidedPlay();
        Check(Tick(play, 2, 2000, settings with { Enabled = false }, false, new Vector2(10, 0), markers, targets, selected, selected) is null,
            "Disabled baseline");
        Check(Tick(play, 2, 2100, settings, false, new Vector2(10, 0), markers, targets, selected, selected) is null,
            "Enabling while already near a tracked altar does not fire an approach cue");
        Check(Tick(play, 2, 2200, settings, false, new Vector2(-25, 0), markers, targets, selected, selected) is null,
            "Leaving outer radius after toggle-on re-arms");
        Check(Tick(play, 2, 2300, settings, false, new Vector2(10, 0), markers, targets, selected, selected) is { Kind: GuidancePromptKind.Approach },
            "Approaching after toggle-on baseline fires once");

        // Completion preempts approach and approach never overwrites completion.
        play = new GuidedPlay();
        var other = new Vector2(120, 0);
        var twoTargets = new List<NavTarget> { Altar("e:10", altar), Altar("e:20", other) };
        var twoMarkers = new List<GuidedPlay.RitualMarker> { Mark(10, altar), Mark(20, other) };
        var twoSelected = new[] { "e:10", "e:20" };
        Check(Tick(play, 3, 1000, settings, false, new Vector2(0, 0), twoMarkers, twoTargets, twoSelected, twoSelected) is null,
            "Two tracked altars baseline far away");
        var approachFirst = Tick(play, 3, 1100, settings, false, new Vector2(10, 0), twoMarkers, twoTargets, twoSelected, twoSelected);
        Check(approachFirst is { Kind: GuidancePromptKind.Approach }, "Approach cue shown first");
        var preempt = Tick(play, 3, 1150, settings, false, new Vector2(10, 0),
            [Mark(10, altar), Mark(20, other, true)], twoTargets, twoSelected, twoSelected);
        Check(preempt is { Kind: GuidancePromptKind.Completion } &&
              preempt.Text.StartsWith("Ritual complete", StringComparison.Ordinal),
            "Completion preempts an active approach cue");
        var stillCompletion = Tick(play, 3, 1200, settings, false, new Vector2(10, 0),
            [Mark(10, altar), Mark(20, other, true)], twoTargets, twoSelected, twoSelected);
        Check(stillCompletion is { Kind: GuidancePromptKind.Completion } && stillCompletion.ExpiresAtMs == preempt!.ExpiresAtMs,
            "Approach state never overwrites an active completion prompt");
        Check(Tick(play, 3, stillCompletion!.ExpiresAtMs, settings, false, new Vector2(10, 0),
            [Mark(10, altar), Mark(20, other, true)], twoTargets, twoSelected, twoSelected) is null,
            "No chained approach cue fires after completion prompt expires while already near");
    }

    private static void ToggleAndSuppressionChecks()
    {
        var grid = new Vector2(20, 20);
        var markers = new List<GuidedPlay.RitualMarker> { Mark(10, grid) };
        var completed = new List<GuidedPlay.RitualMarker> { Mark(10, grid, true) };

        // Completion cue toggle off independently while approach remains available.
        var play = new GuidedPlay();
        var completionOff = On(completion: false, approach: true);
        Check(Tick(play, 1, 1000, completionOff, false, default, markers) is null, "Completion-off baseline");
        Check(Tick(play, 1, 1100, completionOff, false, default, completed) is null,
            "Completion cue off suppresses Ritual complete");
        Check(Tick(play, 1, 1200, On(), false, default, completed) is null,
            "Turning completion cue back on baselines current completed marker without firing");

        // Approach cue toggle off independently while completion still fires.
        play = new GuidedPlay();
        var approach = new Vector2(30, 0);
        var targets = new List<NavTarget> { Altar("e:10", approach) };
        var approached = new List<GuidedPlay.RitualMarker> { Mark(10, approach) };
        var approachOff = On(completion: true, approach: false);
        Check(Tick(play, 1, 1000, approachOff, false, new Vector2(0, 0), approached, targets, ["e:10"], ["e:10"]) is null, "Approach-off baseline far");
        Check(Tick(play, 1, 1100, approachOff, false, new Vector2(10, 0), approached, targets, ["e:10"], ["e:10"]) is null,
            "Approach cue toggle off suppresses Ritual altar nearby");
        Check(Tick(play, 1, 1200, On(), false, new Vector2(10, 0), approached, targets, ["e:10"], ["e:10"]) is null,
            "Turning approach cue on while already near does not fire");

        // Suppression: completion cleared on enumerate panel/Atlas/inactive; closing does not replay stale.
        foreach (var reason in new[] { "inactive", "Atlas", "shop/panel" })
        {
            play = new GuidedPlay();
            long t = 2000;
            Check(Tick(play, 2, t, On(), false, default, [Mark(10, grid)]) is null, $"{reason}: baseline");
            var active = Tick(play, 2, t + 100, On(), false, default, [Mark(10, grid, true)]);
            Check(active is { Kind: GuidancePromptKind.Completion }, $"{reason}: completion before suppression");
            Check(Tick(play, 2, t + 200, On(), true, default, [Mark(10, grid, true)]) is null,
                $"{reason}: prompt clears while suppressed");
            Check(Tick(play, 2, t + 300, On(), false, default, [Mark(10, grid, true)]) is null,
                $"{reason}: closing/unsuppressing does not replay a stale prompt");
            Check(Tick(play, 2, t + 400, On(), false, default, [Mark(11, new Vector2(30, 30))]) is null,
                $"{reason}: unsuppressed fresh incomplete baseline");
            Check(Tick(play, 2, t + 500, On(), false, default,
                    [Mark(10, grid, true), Mark(11, new Vector2(30, 30), true)]) is { Kind: GuidancePromptKind.Completion },
                $"{reason}: new completion after unsuppress still works");
        }

        // Suppression source policy covers inactive game, Atlas and every shop/panel bit or open shop signal.
        Check(!GuidedPlay.IsSuppressed(true, false, GamePanelKind.None, false, false, false),
            "Focused in-game with no panels/Atlas is not suppressed");
        Check(GuidedPlay.IsSuppressed(false, false, GamePanelKind.None) &&
              GuidedPlay.IsSuppressed(true, true, GamePanelKind.None) &&
              GuidedPlay.IsSuppressed(true, false, GamePanelKind.None, ritualRewardsOpen: true) &&
              GuidedPlay.IsSuppressed(true, false, GamePanelKind.None, runeforgeOpen: true) &&
              GuidedPlay.IsSuppressed(true, false, GamePanelKind.None, currencyExchangeOpen: true),
            "Inactive game, Atlas and shop signals suppress prompts");
        foreach (var panel in new[]
                 {
                     GamePanelKind.Inventory, GamePanelKind.Stash, GamePanelKind.Vendor,
                     GamePanelKind.RitualRewards, GamePanelKind.Runeforge, GamePanelKind.CurrencyExchange,
                     GamePanelKind.Atlas, GamePanelKind.Inventory | GamePanelKind.Stash,
                 })
            Check(GuidedPlay.IsSuppressed(true, false, panel),
                $"Open panel bit {panel} suppresses prompts");

        // Master disable clears state and prompts; disabling mid-prompt hides immediately.
        play = new GuidedPlay();
        Check(Tick(play, 3, 1000, On(), false, default, [Mark(10, grid)]) is null, "Master on baseline");
        var shown = Tick(play, 3, 1100, On(), false, default, [Mark(10, grid, true)]);
        Check(shown is not null, "Master on prompt shown");
        Check(Tick(play, 3, 1150, new GuidanceSettings(), false, default, [Mark(10, grid, true)]) is null,
            "Master off clears active prompt");
        Check(Tick(play, 3, 1200, On(), false, default, [Mark(10, grid, true)]) is null,
            "Re-enabling master after completed marker does not replay");
    }
}
