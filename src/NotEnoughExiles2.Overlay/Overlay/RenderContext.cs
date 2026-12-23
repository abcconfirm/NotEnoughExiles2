using System.Globalization;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Grind;
using NotEnoughExiles2.Overlay.Navigation;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay;

/// <summary>
/// A unified navigation target — either a static terrain-tile landmark or an entity POI — addressed
/// by a STABLE STRING id so a selection survives world ticks and (where it matches) re-applies across
/// zones. <see cref="Id"/> is "t:&lt;path&gt;" for tiles, "e:&lt;entityId&gt;" for entities;
/// <see cref="MatchKey"/> (landmark path or entity metadata) is what auto-nav patterns match against;
/// <see cref="Grid"/> is the A* goal cell.
/// </summary>
public readonly record struct NavTarget(string Id, string Name, NumVec2 Grid, string MatchKey, bool IsEntity, bool AutoPath = false,
    bool IsUniqueBoss = false, bool IsTransitionEntity = false, bool IsChest = false, bool IsCommunity = false,
    bool UserDefined = false, string? CanonicalName = null, bool AutoEligible = true, bool Visited = false);

public sealed record CampaignMapMarkers(IReadOnlyDictionary<uint, string> Labels, IReadOnlySet<uint> SuppressedDuplicates);

/// <summary>One selected target's smoothed A* route: the selection-order color slot (0..7) used to pick
/// its route color and the smoothed grid-cell waypoints. Empty <see cref="Points"/> = no path.</summary>
public readonly record struct SelectedPath(int ColorSlot, IReadOnlyList<(int x, int y)> Points, string TargetId);
public readonly record struct ItemSlotHighlight(nint Element, nint Item, float X, float Y, float W, float H, string Badge, string Color);

/// <summary>A monster HP bar to draw, with everything expensive already decided at world rate: the style
/// (width + packed 0xAARRGGBB fill/border colors) was resolved once when the entity set was built; only
/// <see cref="World"/> + <see cref="Frac"/> are refreshed live every render frame (cheap per-entity reads)
/// so the bar tracks the moving monster smoothly. The renderer just projects + fills.</summary>
public readonly record struct HpBarTarget(Vector3 World, float Frac, float Width, uint Fill, float BorderWidth, uint Border);

/// <summary>A priced ground-item label drawn over the in-world loot icon. <see cref="World"/> is the
/// dropped item's world position (projected via the camera matrix, like HP bars). <see cref="Name"/> is
/// the resolved unique name (from the art→price map — shown even for UNIDENTIFIED items), <see cref="Value"/>
/// the formatted price, and <see cref="Highlight"/> whether it's above the configured value threshold
/// (→ border). Built at world rate in RadarApp; the renderer only projects + draws.</summary>
/// <summary><see cref="ShowName"/> = draw the resolved item NAME above the value (with a backing panel) —
/// used for UNIDENTIFIED uniques, whose name the game hides. When false (identified uniques, runes,
/// essences, currency…) only the value is drawn in a compact chip. <see cref="Highlight"/> adds a border.</summary>
public readonly record struct ItemLabel(Vector3 World, string Name, string Value, bool Highlight, bool ShowName, uint Color = 0);

/// <summary>One atlas node to highlight. <see cref="X"/>/<see cref="Y"/> are the node's canvas-space
/// RelativePos; the renderer projects them to screen via the atlas transform (scale + offset).</summary>
/// <summary><see cref="Element"/> is the node's UiElement address; the render thread re-reads its
/// RelativePos into <see cref="X"/>/<see cref="Y"/> every frame so rings track atlas pan smoothly (the
/// X/Y published by the world walk are the last-known fallback). 0 = no live element.</summary>
/// <summary><see cref="ContentIcons"/> are resolved content-icon asset basenames (e.g.
/// "AtlasIconContentBreach") drawn in a row above the node (#5); null/empty = no icons. <see cref="Visible"/>
/// is the node's live in-game visibility — icons are suppressed on visible nodes (the game draws its own
/// there) and shown on fogged/off-screen ones.</summary>
public readonly record struct AtlasMark(float X, float Y, bool Selected, bool HasContent, bool Visited, bool Unlocked, int Biome, int IconType, string? Label = null, string? Color = null, string? ArrowLabel = null, string? ArrowColor = null, bool Nav = false, nint Element = 0, IReadOnlyList<string>? ContentIcons = null, bool Visible = false);

/// <summary>One auto-route polyline from the player's current atlas node (or the accessible frontier) to a
/// tracked target tile. <see cref="Points"/> are canvas-space node centers (relPos), projected with the
/// same atlas transform as the marks; <see cref="Color"/> is the target rule's ring colour ("#RRGGBB" or
/// null → default); <see cref="Hops"/> is the number of map steps (drawn as a chip at the target);
/// <see cref="Strong"/> draws a bolder line.</summary>
public readonly record struct AtlasRouteInfo(IReadOnlyList<NumVec2> Points, string? Color, int Hops, bool Strong = false);

/// <summary>One reward price or modifier recommendation in the "Runeshape Combinations" panel. <see cref="X"/>/<see cref="Y"/>/
/// <see cref="W"/>/<see cref="H"/> are the reward row's SCREEN rect (already scaled, from Poe2Runeforge);
/// the renderer draws <see cref="Text"/> (e.g. "5.4 ex") in <see cref="Color"/> (packed 0xAARRGGBB) just
/// outside the row. Advice without a unique row has a zero-sized rect and uses a banner.</summary>
public readonly record struct RuneLabel(float X, float Y, float W, float H, string Text, uint Color, bool Advice = false);

/// <summary>A priced reward in the post-ritual TRIBUTE SHOP. <see cref="X"/>/<see cref="Y"/>/<see cref="W"/>/
/// <see cref="H"/> are the reward tile's SCREEN rect (already scaled, from <c>Poe2Live.ReadRitualRewards</c>);
/// the renderer draws <see cref="Text"/> (e.g. "12 ex") in <see cref="Color"/> (packed 0xAARRGGBB) on the
/// tile, with a border when <see cref="Highlight"/>. Built at world rate in RadarApp; the renderer positions
/// + draws. Drawn whenever the tribute shop is open.</summary>
public readonly record struct RitualLabel(float X, float Y, float W, float H, string Text, uint Color, bool Highlight, int Slot = -1);

/// <summary>One concise advisor verdict drawn on its own reward tile. <see cref="X"/>..<see cref="H"/> are
/// the exact reward tile rect from the same live read, and <see cref="Slot"/> ties it to that reward even
/// when other rewards are unpriced or filtered out.</summary>
public readonly record struct RitualDecisionLabel(float X, float Y, float W, float H, int Slot, string Text, uint Color);

/// <summary>Compact noninteractive panel-local summary (known tribute, planned remaining, rerolls and
/// recommendation) placed outside the reward grid and clamped to the screen by the world thread.</summary>
public readonly record struct RitualSummaryLabel(float X, float Y, float W, float H, string Line1, string Line2, uint Color);

/// <summary>Freshness and independent-toggle gates shared by the overlay render path and offline tests.</summary>
public static class RitualOverlayPolicy
{
    public const int StaleMs = 2000;
    public static int ScanIntervalMs(bool hasRewards) => hasRewards ? 450 : 3000;

    public static bool IsFresh(bool open, bool inGame, uint liveAreaHash, uint snapshotAreaHash,
        DateTime capturedUtc, DateTime nowUtc)
    {
        if (!open || !inGame || liveAreaHash != snapshotAreaHash || capturedUtc == default) return false;
        if (nowUtc < capturedUtc) return false;
        return (nowUtc - capturedUtc).TotalMilliseconds <= StaleMs;
    }

    public static bool ShowPriceChips(bool priceChipsEnabled, bool snapshotFresh) =>
        priceChipsEnabled && snapshotFresh;

    public static bool ShowAdvice(bool advisorEnabled, bool snapshotFresh) =>
        advisorEnabled && snapshotFresh;
}

/// <summary>Pure layout/formatting helpers for the Ritual overlay's tile labels and summary panel.</summary>
public static class RitualOverlayLayout
{
    private const float Margin = 4f;
    private const float Gap = 8f;
    private const float SummaryHeight = 36f;
    private const float CharWidth = 7.3f;

    public static bool Intersects(float ax, float ay, float aw, float ah, float bx, float by, float bw, float bh) =>
        ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by;

    public static bool FitsScreen(float x, float y, float w, float h, float screenW, float screenH) =>
        x >= Margin - 0.01f && y >= Margin - 0.01f &&
        x + w <= screenW - Margin + 0.01f && y + h <= screenH - Margin + 0.01f;

    public static (float X, float Y, float W, float H) PlaceSummary(
        IReadOnlyList<(float X, float Y, float W, float H)>? rewards,
        float screenW, float screenH, float desiredW, float desiredH)
    {
        var w = MathF.Min(MathF.Max(1f, desiredW), MathF.Max(1f, screenW - 2f * Margin));
        var h = MathF.Min(MathF.Max(1f, desiredH), MathF.Max(1f, screenH - 2f * Margin));
        var rects = new List<(float X, float Y, float W, float H)>();
        if (rewards != null)
            foreach (var r in rewards)
                if (float.IsFinite(r.X) && float.IsFinite(r.Y) && float.IsFinite(r.W) && float.IsFinite(r.H) &&
                    r.W > 0 && r.H > 0)
                    rects.Add(r);
        bool Clear(float x, float y) =>
            FitsScreen(x, y, w, h, screenW, screenH) &&
            !rects.Any(r => Intersects(x, y, w, h, r.X, r.Y, r.W, r.H));
        float ClampX(float v) => Math.Clamp(v, Margin, MathF.Max(Margin, screenW - w - Margin));
        float ClampY(float v) => Math.Clamp(v, Margin, MathF.Max(Margin, screenH - h - Margin));

        if (rects.Count > 0)
        {
            var minX = rects.Min(r => r.X);
            var minY = rects.Min(r => r.Y);
            var maxX = rects.Max(r => r.X + r.W);
            var maxY = rects.Max(r => r.Y + r.H);
            var cx = (minX + maxX) / 2f;
            var cy = (minY + maxY) / 2f;
            var candidates = new (float X, float Y)[]
            {
                (ClampX(cx - w / 2f), minY - h - Gap),          // above the reward grid
                (ClampX(cx - w / 2f), maxY + Gap),              // below the reward grid
                (minX - w - Gap, ClampY(cy - h / 2f)),          // left of the reward grid
                (maxX + Gap, ClampY(cy - h / 2f)),              // right of the reward grid
                (Margin, Margin), (screenW - w - Margin, Margin),
                (Margin, screenH - h - Margin), (screenW - w - Margin, screenH - h - Margin),
            };
            foreach (var c in candidates)
                if (Clear(c.X, c.Y)) return (c.X, c.Y, w, h);
        }
        var fallbacks = new (float X, float Y)[]
        {
            (Margin, Margin), (screenW - w - Margin, Margin),
            (Margin, screenH - h - Margin), (screenW - w - Margin, screenH - h - Margin),
        };
        foreach (var c in fallbacks)
            if (Clear(c.X, c.Y)) return (c.X, c.Y, w, h);
        // Hide the summary if every placement would obscure rewards.
        return (Margin, Margin, 0, 0);
    }

    public static IReadOnlyList<RitualDecisionLabel> BuildDecisionLabels(
        RitualPagePlan plan, IReadOnlyList<Poe2Live.RitualReward> rewards)
    {
        var labels = new List<RitualDecisionLabel>(plan.Rewards.Count);
        foreach (var d in plan.Rewards)
        {
            // Ignored rewards stay unmarked so the picks stand out.
            if (d.Action == RitualRewardAction.Pass || d.Slot < 0 || d.Slot >= rewards.Count) continue;
            var r = rewards[d.Slot];
            labels.Add(new RitualDecisionLabel(r.X, r.Y, r.W, r.H, d.Slot,
                DecisionText(d.Action), d.Chase ? ChaseColor : DecisionColor(d.Action)));
        }
        return labels;
    }

    public const uint ChaseColor = 0xFFFFB000u;

    public static string DecisionText(RitualRewardAction action) => action switch
    {
        RitualRewardAction.Take => "TAKE",
        RitualRewardAction.Defer => "DEFER",
        RitualRewardAction.Pass => "PASS",
        _ => "CHECK",
    };

    public static uint DecisionColor(RitualRewardAction action) => action switch
    {
        RitualRewardAction.Take => 0xFF66E066u,
        RitualRewardAction.Defer => 0xFFE6C84Du,
        RitualRewardAction.Pass => 0xFFE06666u,
        _ => 0xFF8FE3FFu,
    };

    public static RitualSummaryLabel BuildSummary(
        RitualPagePlan plan, IReadOnlyList<Poe2Live.RitualReward> rewards, int screenWidth, int screenHeight,
        IReadOnlyList<(float X, float Y, float W, float H)>? header = null)
    {
        static string Number(double? value) => value is { } v && double.IsFinite(v)
            ? v.ToString("0.##", CultureInfo.InvariantCulture) : "?";
        var before = Number(plan.TributeBefore);
        var after = plan.TributeAfterReroll ?? plan.TributeAfterActions;
        var rerolls = plan.RerollsRemaining?.ToString(CultureInfo.InvariantCulture) ?? "?";
        var balance = after != null && after == plan.TributeBefore ? before : $"{before} -> {Number(after)}";
        var line1 = $"Tribute {balance}  Rerolls {rerolls}";
        if (plan.RerollsRemaining is > 0)
        {
            line1 += $" (cost {Number(plan.RerollCost)})";
            // A CHECK or KEEP is not a planned reroll. Show its possible outcome separately.
            if (!plan.RecommendReroll && plan.TributeAfterActions is { } left &&
                plan.RerollCost is { } fee && left >= fee)
                line1 += $"  If rerolled: {Number(left - fee)}";
        }
        var recommendation = string.IsNullOrWhiteSpace(plan.Banner) ? "Check" : plan.Banner.Trim();
        var chase = plan.Rewards.FirstOrDefault(r => r.Chase);
        var picks = plan.Rewards.Any(r => r.Action is RitualRewardAction.Take or RitualRewardAction.Defer);
        var line2 = chase is not null
                ? $"{chase.Name.ToUpperInvariant()}: {DecisionText(chase.Action)}" + (chase.Action == RitualRewardAction.Check
                    ? chase.Reason.Contains(RitualAdvisor.CheckFeesHint, StringComparison.Ordinal)
                        ? $" · {RitualAdvisor.CheckFeesHint}" : " · DO NOT REROLL" : " FIRST")
            : plan.Reason.Contains(RitualAdvisor.CheckFeesHint, StringComparison.Ordinal)
                ? $"CHECK · {RitualAdvisor.CheckFeesHint}"
            : plan.RecommendReroll && picks ? "Recommendation: MARKED ITEMS, THEN REROLL"
            : $"Recommendation: {recommendation.ToUpperInvariant()}";
        var color = chase is not null ? ChaseColor
            : recommendation.Equals("Reroll", StringComparison.OrdinalIgnoreCase) ? 0xFFE6C84Du
            : recommendation.Equals("Keep", StringComparison.OrdinalIgnoreCase) ? 0xFF66E066u
            : 0xFF8FE3FFu;
        var desiredW = MathF.Max(150f, MathF.Max(line1.Length, line2.Length) * CharWidth + 16f);
        var rects = new List<(float X, float Y, float W, float H)>(rewards.Count);
        foreach (var r in rewards) rects.Add((r.X, r.Y, r.W, r.H));
        if (header != null) rects.AddRange(header);
        var (x, y, w, h) = PlaceSummary(rects, screenWidth, screenHeight, desiredW, SummaryHeight);
        return new RitualSummaryLabel(x, y, w, h, line1, line2, color);
    }
}

/// <summary>A value chip drawn ON the game's own loot-tag UI element. <see cref="X"/>/<see cref="Y"/>/
/// <see cref="W"/>/<see cref="H"/> are the tag's live SCREEN rect (game-computed via
/// <c>Poe2Live.TryUiElementRect</c> → no world projection, no jitter, perfectly aligned); the renderer
/// draws <see cref="Value"/> just past the right edge, with a border when <see cref="Highlight"/>. The match
/// is made at world rate (the tag's text == the item name == the price key); the rect is re-read every
/// render frame so the chip tracks the tag as the player moves.</summary>
public readonly record struct LootTagLabel(float X, float Y, float W, float H, string Value, bool Highlight, uint Color = 0);

/// <summary>The hover price bar for the item under the cursor (inventory/stash/vendor). <see cref="X"/>..<see
/// cref="H"/> is the game tooltip's content box; the renderer draws a single-line styled bar aligned to its
/// width, just below its bottom edge (snapping above the top when near the screen bottom). <see cref="Text"/>
/// is the value (stacks include the "(N × unit)" breakdown). Border/emphasis when <see cref="Highlight"/>.</summary>
public readonly record struct HoverPriceLabel(float X, float Y, float W, float H, string Text, string Sub, bool Highlight, uint Color = 0,
    string? CardTitle = null, IReadOnlyList<string>? CardLines = null, uint CardColor = 0);

/// <summary>One row of the Currency Exchange order-book ladder, aggregated at world rate in RadarApp.
/// <see cref="Ratio"/> is Get/Give for the row; <see cref="Stock"/> is its listed count; <see cref="CumStock"/>
/// is the running cumulative listed count down the ladder; <see cref="Top"/> marks the first (best-rate)
/// offered row for highlighting. Carried in <see cref="RenderContext"/> so the renderer just draws it.</summary>
// One ladder tier: Ratio (normalized want-per-have), Stock/CumStock in the listed currency (want on the available side), and the
// tier order's raw integer Give/Get amounts. Top is a visual best-rate marker only, not a trade-direction recommendation.
public readonly record struct ExchangeRow(double Ratio, long Stock, long CumStock, bool Top, long Give = 0, long Get = 0);

/// <summary>One reward a runeshape monolith will offer (computed BEFORE the panel is opened, from the
/// device→station read + offline catalog). <see cref="Ex"/> is the priced full-stack value in Exalted
/// (0 = unpriced); <see cref="Runes"/> is the rune pattern (for tooltips/detail).</summary>
public readonly record struct MonolithReward(string Name, int Count, double Ex, int Size, string Runes, uint Color = 0);

/// <summary>A runeshape monolith to mark on the map. <see cref="Grid"/> is the device's grid position
/// (projected like an entity dot / landmark); <see cref="Holes"/> is N (the slot count, drawn as a badge);
/// <see cref="BestEx"/>/<see cref="BestName"/> is its most valuable offered reward; <see cref="Color"/>
/// (packed 0xAARRGGBB) is the value tier. <see cref="Rewards"/> is the full priced offer set (panel +
/// dashboard), value-sorted. Built at world rate in RadarApp; the renderer projects + draws.</summary>
public sealed record MonolithMarker(
    NumVec2 Grid, int Holes, bool IsUnique, bool Collected, string AnchorName,
    double BestEx, string BestName, uint Color, IReadOnlyList<MonolithReward> Rewards);

/// <summary>One numbered explosive placement on the route.</summary>
public readonly record struct ExpeditionStepMark(int Index, NumVec2 Grid, Vector3 World, bool PlacedNear, bool Next = false)
{
    public static ExpeditionStepMark[] Build(IReadOnlyList<ExpeditionPlanner.PlannedStep> steps, Poe2Expedition.Snapshot snap)
    {
        var marks = steps.Select(s => new ExpeditionStepMark(s.Index, s.Grid, s.World, false)).ToArray();
        // One placed explosive can confirm at most one nearby step.
        int matched = 0;
        foreach (var placed in snap.PlacedExplosives)
        {
            var grid = new NumVec2(placed.X, placed.Y) / Poe2.WorldToGridRatio;
            int closest = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < marks.Length; i++)
            {
                var distance = NumVec2.DistanceSquared(grid, marks[i].Grid);
                if (!marks[i].PlacedNear && distance <= 25f && distance < nearest)
                {
                    closest = i;
                    nearest = distance;
                }
            }
            if (closest < 0) continue;
            marks[closest] = marks[closest] with { PlacedNear = true };
            matched++;
        }

        // The HUD can still count charges outside the visible entity set.
        if (snap.CounterVerified && snap.RemainingExplosives == 0) return marks;
        int spent = Math.Max(snap.PlacedExplosives.Count, snap.CounterVerified ? snap.TotalExplosives - snap.RemainingExplosives : 0);
        int unmatched = spent - matched;
        for (int i = 0; i < marks.Length; i++)
        {
            if (marks[i].PlacedNear) continue;
            if (unmatched > 0) { unmatched--; continue; }
            marks[i] = marks[i] with { Next = true };
            break;
        }
        return marks;
    }
}

/// <summary>One dangerous/bricking remnant to mark with a red X so the user sees why the explosive path curves around it.</summary>
public readonly record struct ExpeditionWarningMark(NumVec2 Grid, Vector3 World, string Reason);

/// <summary>Immutable per-frame Expedition overlay payload: explosive placement circles, connecting path,
/// numbered markers, and red X warning markers on avoided remnants (no in-game settings/score UI).</summary>
public sealed record ExpeditionOverlayData(
    NumVec2 DetonatorGrid,
    Vector3 DetonatorWorld,
    float RadiusGrid,
    float RadiusWorld,
    IReadOnlyList<ExpeditionStepMark> PlannedSteps,
    IReadOnlyList<Vector3> PlacedExplosives,
    IReadOnlyList<ExpeditionWarningMark> Warnings,
    bool ShowPlannedCircles,
    bool ShowPlacedCircles,
    bool MergeCircles,
    bool ShowPathInWorld,
    bool ShowPathOnMap,
    bool ShowWarnings,
    string PlannedCircleColor,
    string PlacedCircleColor,
    string WorldPathColor,
    string MapPathColor);

/// <summary>What the PoE2 renderer needs each frame. Built fresh by <see cref="RadarApp"/>.</summary>
public sealed record RenderContext(
    bool InGame,
    bool Active,            // PoE2 is the foreground window — draw nothing when false
    int WindowWidth,
    int WindowHeight,
    NumVec2 PlayerGrid,
    // Live (render-rate) player world position incl. Z; anchors the world-ground guidance line at the
    // player's feet. Null when unavailable (not in game / read failed). NOT from the entity list (the
    // local player is filtered out of that), so it's correct even when alive/dead state changes.
    Vector3? PlayerWorld,
    Poe2Live.MapUi Map,
    IReadOnlyList<Poe2Live.EntityDot> Entities,
    IReadOnlyList<Poe2Live.Landmark> Landmarks,
    uint AreaHash,
    Poe2Live.TerrainData? Terrain,
    // Live projection calibration (adjustable at runtime).
    float ScaleMul,
    float OffsetX,
    float OffsetY,
    // Area / character HUD.
    string AreaCode,
    int CharLevel,
    // WorldToScreen matrix (16 floats, row-major) for world-space nameplates; null if unavailable.
    float[]? CameraMatrix,
    // ── Phase 1 features (all gated by their settings flag below). ──
    // Feature flags mirrored from RadarSettings.
    bool HideJunk,
    bool ShowPath,
    bool UseCuratedLandmarks,
    // Radar display toggles.
    bool ShowMonsters,
    bool ShowTerrain,
    bool ShowPlayerBlip,
    // Monster HP-bar (nameplate) toggles by rarity.
    bool HpBarNormal,
    bool HpBarMagic,
    bool HpBarRare,
    bool HpBarUnique,
    // Smoothed guidance route per selected target, each carrying its selection-order color slot.
    IReadOnlyList<SelectedPath> SelectedPaths,
    // ── User-tweakable icon style table + HP-bar geometry (mirrored from RadarSettings). ──
    RadarStyles Styles,
    HpBarSettings HpBars,
    // Monster HP bars: style decided at world rate, position/HP refreshed live each render frame so bars
    // track moving mobs smoothly. Null/empty → none. Replaces the old per-frame resolve over all entities.
    IReadOnlyList<HpBarTarget>? HpBarTargets,
    // Walkable-terrain bitmap colors/transparency (mirrored from RadarSettings).
    TerrainSettings TerrainStyle,
    // Priced ground-item labels (unique drops) to draw over their in-world loot icons. Null/empty → none.
    IReadOnlyList<ItemLabel>? ItemLabels = null,
    // ── Unified display-rule engine (Phase 1). Resolves an entity to the first matching display rule
    // (or null → not drawn); the rule says hide or how to draw (shape/color/size/label). Replaces the
    // watched/mechanic/category dot decision in DrawMap. Null only if not wired (defensive). ──
    Func<Poe2Live.EntityDot, Web.DisplayRule?>? Resolve = null,
    // Tile-landmark styling resolver (Phase 2b): given a tile path, the matching "Tile"-category rule
    // (styling pass) or null. Lets a rule restyle/hide a surfaced landmark; null → default Landmark style.
    Func<string, Web.DisplayRule?>? ResolveTile = null,
    // ── Atlas overlay (takes precedence over the minimap/radar when the Atlas screen is open). ──
    bool AtlasOpen = false,                       // the Atlas screen is open → draw atlas highlights + route, suppress radar
    IReadOnlyList<AtlasMark>? AtlasNodes = null,   // tracked/arrowed nodes to highlight (canvas-space coords)
    // Atlas canvas→screen homography coefficients (h0..h7; h8=1). Shear/persp 0 ⇒ plain affine.
    float AtlasScale = 0.5f,   // h0
    float AtlasScaleY = 0.5f,  // h4
    float AtlasOffX = 0f,      // h2
    float AtlasOffY = 0f,      // h5
    float AtlasShearX = 0f,    // h1
    float AtlasShearY = 0f,    // h3
    float AtlasPersX = 0f,     // h6
    float AtlasPersY = 0f,     // h7
    // Atlas route (F10 workflow): START/END tiles in canvas-space (relPos), and the graph path between them.
    // Projected with the same atlas homography as the marks. Start/End draw as markers even before a path
    // exists; AtlasRoute (≥2 pts) is the graph polyline, else the renderer draws a straight START→END line.
    NumVec2? AtlasStart = null,
    NumVec2? AtlasEnd = null,
    IReadOnlyList<NumVec2>? AtlasRoute = null,
    // Auto-routing (improvement 1): the player's CURRENT atlas node (canvas-space relPos, drawn as a
    // "you are here" marker) and one route per tracked target from there/the accessible frontier. Both
    // projected with the atlas homography. Null/empty when auto-routing is off or no current node is known.
    NumVec2? AtlasCurrent = null,
    IReadOnlyList<AtlasRouteInfo>? AtlasAutoRoutes = null,
    // Draw a biome-coloured border around tracked atlas labels (improvement 2). Mirrored from settings.
    bool AtlasBiomeBorder = true,
    // On-node content icons (#5): master toggle + icon height (px). Icons themselves are carried per-mark
    // in AtlasMark.ContentIcons; the renderer looks each basename up in its AtlasIconCache.
    bool AtlasContentIcons = true,
    float AtlasContentIconSize = 26f,
    // Route chevron spacing (#4): gap between directional arrowheads along a route, ×chevron size.
    float AtlasRouteArrowSpacing = 8f,
    // DEBUG: draw every node's coverage ring (mirrors RadarSettings.AtlasDrawAll). When false, only
    // tracked/nav/arrow nodes get a ring; untracked fogged nodes draw their content icons alone.
    bool AtlasDrawAll = false,
    // Priced "Runeshape Combinations" reward labels (screen-space; drawn whenever the panel is open).
    IReadOnlyList<RuneLabel>? RuneLabels = null,
    // Priced ritual tribute-shop reward labels (screen-space; drawn whenever the shop is open).
    IReadOnlyList<RitualLabel>? RitualRewards = null,
    // Advisor verdict labels on their own reward tiles and the compact panel-local summary (null when off/stale).
    IReadOnlyList<RitualDecisionLabel>? RitualDecisions = null,
    RitualSummaryLabel? RitualSummary = null,
    // Value chips drawn ON the game's own loot tags (screen-space rects, re-read live each frame). Covers
    // items the game already names; unidentified uniques use the world-projected ItemLabels instead.
    IReadOnlyList<LootTagLabel>? LootTags = null,
    // Hover price chip for the item under the cursor (inventory/stash/vendor). Null → nothing hovered.
    HoverPriceLabel? HoverPrice = null,
    // Runeshape monoliths to mark on the map (value-coloured icon + N badge + value/reward label) and
    // list in the nearby-monolith panel. World-space (grid). Null/empty → none.
    IReadOnlyList<MonolithMarker>? Monoliths = null,
    bool ShowMonolithPanel = true,
    // When true the monolith panel is shrunk to just its clickable title bar (toggled by clicking the header).
    bool MonolithPanelCollapsed = false,
    // ── Currency Exchange (Kalguur market) order-book depth panel (screen-space, top-right). Only populated
    //    when the exchange panel is open; Offered/Wanted are the aggregated ladders, Summary the neutral
    //    best-offered/reverse-reference header. Mirrors the RuneLabels/Monoliths render-input pattern. ──
    bool ExchangeOpen = false,
    IReadOnlyList<ExchangeRow>? ExchangeOffered = null,
    IReadOnlyList<ExchangeRow>? ExchangeWanted = null,
    string? ExchangeSummary = null,
    int ExchangeHaveQty = 0,           // actual in-game "I Have" quantity (0 = blank/unknown)
    string? ExchangeFillNote = null,   // whole-lot fill headline for that in-game quantity
    float ExchangePanelX = 0f,         // exchange-window screen rect top-left (pin anchor; 0 = default corner)
    float ExchangePanelY = 0f,
    bool ExchangeCollapsed = false,
    BattlefieldAdvisor.Plan? BattlefieldPlan = null, // read-only Conquerors placement suggestions
    // ── Classic Expedition explosive placement & pathing overlay (strictly circles, path, and red X warnings). ──
    ExpeditionOverlayData? Expedition = null,
    IReadOnlyList<ItemSlotHighlight>? ItemHighlights = null,
    CampaignMapMarkers? CampaignMarkers = null,
    NotEnoughExiles2.Overlay.Items.StashValueSnapshot? StashValue = null,
    StashValueSettings? StashValueConfig = null,
    MapOverlayDecision MapOverlay = default,
    // Optional immutable HUD snapshot (preformatted at world rate; null when disabled/hidden/not in map).
    GrindHudSnapshot? GrindHud = null,
    GuidancePrompt? Guidance = null,
    RitualRangeFrame? RitualRange = null,
    IReadOnlyList<BuffChip>? BuffBar = null);
