namespace NotEnoughExiles2.Core.Game;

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

public readonly record struct MapOverlayDecision(bool DrawMap, bool DrawWorldPaths);

public static class MapPanelPolicy
{
    public const GamePanelKind SidePanels =
        GamePanelKind.Inventory | GamePanelKind.Stash | GamePanelKind.Vendor;

    private const GamePanelKind FullscreenPanels =
        GamePanelKind.RitualRewards | GamePanelKind.Runeforge | GamePanelKind.CurrencyExchange | GamePanelKind.Atlas;

    public static bool ShouldScanOpenPanels(bool itemFeaturesEnabled, bool potentialItemPanel) =>
        itemFeaturesEnabled || potentialItemPanel;

    public static MapOverlayDecision Decide(Poe2Live.MapUi map, bool atlasOpen, GamePanelKind panels)
    {
        if (map.HudHidden || map.Zoom is not (> 0.05f and < 8f) || atlasOpen || (panels & FullscreenPanels) != 0) return default;
        // Side panel discovery can lag behind the game. It must never gate the live map.
        return new(map.IsVisible || map.MinimapVisible, !map.IsVisible && (panels & SidePanels) == 0);
    }

    public static bool TryProject(Poe2Live.MapUi map, float width, float height, float offsetX, float offsetY,
        out Poe2Live.MapRect clip, out System.Numerics.Vector2 center)
    {
        var b = map.Bounds;
        var scale = height / (float)Poe2.UiElement.BaseResH;
        clip = new(b.X * scale, b.Y * scale, b.Width * scale, b.Height * scale);
        center = new(clip.X + clip.Width / 2 + map.ShiftX, clip.Y + clip.Height / 2 + map.ShiftY);
        if (map.IsVisible) center += new System.Numerics.Vector2(offsetX, offsetY - 20f);
        return (map.IsVisible || map.MinimapVisible) && map.Zoom is > 0.05f and < 8f &&
            float.IsFinite(center.X) && float.IsFinite(center.Y) &&
            clip.Width > 1 && clip.Height > 1 && clip.X >= -1 && clip.Y >= -1 &&
            clip.X + clip.Width <= width + 1 && clip.Y + clip.Height <= height + 1;
    }
}
