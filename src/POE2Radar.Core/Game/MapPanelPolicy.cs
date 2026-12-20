namespace POE2Radar.Core.Game;

/// <summary>Game GUI panels already identified by validated readers (no new offsets).</summary>
[Flags]
public enum GamePanelKind
{
    None = 0,
    Inventory = 1 << 0,
    Stash = 1 << 1,
    Vendor = 1 << 2,
    RitualRewards = 1 << 3,
    Runeforge = 1 << 4,
    CurrencyExchange = 1 << 5,
    Atlas = 1 << 6,
}

/// <summary>Snapshot of the panels known to be open at the last world tick.</summary>
public readonly record struct GamePanelState(GamePanelKind OpenPanels)
{
    public static readonly GamePanelState None = new(GamePanelKind.None);
    public bool Has(GamePanelKind kind) => (OpenPanels & kind) != 0;
    public GamePanelState Without(GamePanelKind kind) => new(OpenPanels & ~kind);
}

/// <summary>Which radar/map layer set the renderer should draw this frame.</summary>
public enum MapOverlayMode
{
    /// <summary>Do not draw the big map or the world-path fallback (atlas or panel suppression).</summary>
    Hidden = 0,
    /// <summary>The big map is closed: existing world-space ground path overlay.</summary>
    WorldPaths = 1,
    /// <summary>The big map is open and clear: draw the full map layer bundle.</summary>
    Map = 2,
}

/// <summary>Render decision for the Tab map overlay. Kept pure so it can be tested offline.</summary>
public readonly record struct MapOverlayDecision(
    MapOverlayMode Mode,
    GamePanelKind OpenPanels,
    GamePanelKind BlockingPanels,
    bool FollowedGameShift)
{
    public bool DrawMap => Mode == MapOverlayMode.Map;
    public bool DrawWorldPaths => Mode == MapOverlayMode.WorldPaths;
    public bool MapSuppressed => Mode == MapOverlayMode.Hidden && BlockingPanels != GamePanelKind.None;
}

/// <summary>
/// Conservative panel-aware visibility policy for the Tab map overlay.
///
/// <para>Fullscreen/reward panels (Ritual rewards, Runeforge, Currency Exchange) always hide the
/// radar map bundle while the Tab map is otherwise visible. Side item panels (Inventory, Stash,
/// Vendor) hide it by default because the game can shift/resize its own map layout without a
/// validated shift signal. The experimental opt-in follows the game's live <c>MapUi.Shift</c>
/// unchanged (the renderer adds no panel offset, so shifts already reflected by the game map are
/// never double-applied); when no live map transform is available it falls back to hiding.</para>
///
/// <para>The policy only controls the radar map bundle. Atlas mode and non-map overlays are
/// decided independently by the renderer so price labels, hover cards, highlights, Exchange and
/// the Atlas overlay are preserved.</para>
/// </summary>
public static class MapPanelPolicy
{
    public const GamePanelKind SidePanels =
        GamePanelKind.Inventory | GamePanelKind.Stash | GamePanelKind.Vendor;

    public const GamePanelKind FullscreenPanels =
        GamePanelKind.RitualRewards | GamePanelKind.Runeforge | GamePanelKind.CurrencyExchange;

    public const GamePanelKind BlockingPanels = SidePanels | FullscreenPanels;

    /// <summary>Single map-center formula used by the renderer. Only the game's live MapUi shift
    /// (plus the existing default shift and manual calibration) is applied — panel awareness never
    /// adds an offset on top, so a shift already reflected by the game is not double-applied.</summary>
    public static (float X, float Y) MapCenter(
        float windowWidth, float windowHeight, Poe2Live.MapUi map, float offsetX, float offsetY) =>
        (windowWidth * 0.5f + map.ShiftX + offsetX,
         windowHeight * 0.5f + map.ShiftY - 20f + offsetY);

    public static MapOverlayDecision Decide(
        bool mapVisible,
        bool atlasOpen,
        GamePanelKind openPanels,
        bool experimentalFollowSidePanelShift = false,
        bool gameMapTransformAvailable = true)
    {
        var atlas = atlasOpen || (openPanels & GamePanelKind.Atlas) != 0;
        var allOpen = openPanels | (atlas ? GamePanelKind.Atlas : GamePanelKind.None);
        var blocking = openPanels & BlockingPanels;
        if (atlas)
        {
            // The renderer's Atlas branch replaces the radar map; keep the atlas overlay itself intact.
            return new(MapOverlayMode.Hidden, allOpen, blocking | GamePanelKind.Atlas, false);
        }
        if (!mapVisible)
            return new(MapOverlayMode.WorldPaths, allOpen, blocking, false);
        if (blocking == GamePanelKind.None)
            return new(MapOverlayMode.Map, allOpen, blocking, false);

        // Experimental: only single-side item panels can defer to the game's own live map transform.
        // Any fullscreen panel, or a missing map transform, stays conservatively hidden. Drawing the
        // map here uses the existing MapUi.Shift path unchanged -> no extra/duplicate offset.
        if (experimentalFollowSidePanelShift && gameMapTransformAvailable &&
            (blocking & ~SidePanels) == GamePanelKind.None)
            return new(MapOverlayMode.Map, allOpen, blocking, true);

        return new(MapOverlayMode.Hidden, allOpen, blocking, false);
    }
}
