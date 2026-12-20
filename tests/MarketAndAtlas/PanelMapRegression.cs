using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;

internal static class PanelMapRegression
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        // Normal Tab map (no panels) still draws the full map bundle.
        var normal = MapPanelPolicy.Decide(mapVisible: true, atlasOpen: false, GamePanelKind.None);
        Check(normal.Mode == MapOverlayMode.Map && normal.DrawMap && !normal.DrawWorldPaths &&
              normal.BlockingPanels == GamePanelKind.None && !normal.FollowedGameShift,
            "Normal Tab map draws map layers without suppression");
        var mapClosed = MapPanelPolicy.Decide(mapVisible: false, atlasOpen: false, GamePanelKind.None);
        Check(mapClosed.Mode == MapOverlayMode.WorldPaths && mapClosed.DrawWorldPaths && !mapClosed.DrawMap,
            "Closed Tab map keeps the existing world-path fallback");

        // Ritual rewards + Tab: suppress the whole map bundle over the reward GUI.
        var ritualTab = MapPanelPolicy.Decide(true, false, GamePanelKind.RitualRewards);
        Check(ritualTab.Mode == MapOverlayMode.Hidden && !ritualTab.DrawMap && !ritualTab.DrawWorldPaths &&
              ritualTab.MapSuppressed && ritualTab.BlockingPanels == GamePanelKind.RitualRewards,
            "Ritual rewards + Tab hides map layers and world paths");
        var ritualClosedMap = MapPanelPolicy.Decide(false, false, GamePanelKind.RitualRewards);
        Check(ritualClosedMap.Mode == MapOverlayMode.WorldPaths && !ritualClosedMap.MapSuppressed,
            "Closed map with Ritual open leaves existing world paths unchanged");

        // Inventory shift/fallback: default hides; experimental follow relies on MapUi unchanged;
        // missing map transform or a fullscreen panel falls back to hiding.
        var inventory = MapPanelPolicy.Decide(true, false, GamePanelKind.Inventory);
        Check(inventory.Mode == MapOverlayMode.Hidden && inventory.MapSuppressed &&
              inventory.BlockingPanels == GamePanelKind.Inventory && !inventory.FollowedGameShift,
            "Inventory open hides map by default");
        var inventoryFollow = MapPanelPolicy.Decide(true, false, GamePanelKind.Inventory,
            experimentalFollowSidePanelShift: true, gameMapTransformAvailable: true);
        Check(inventoryFollow.Mode == MapOverlayMode.Map && inventoryFollow.DrawMap && inventoryFollow.FollowedGameShift,
            "Experimental side-panel follow keeps the map aligned to the live game transform");
        var inventoryNoTransform = MapPanelPolicy.Decide(true, false, GamePanelKind.Inventory,
            experimentalFollowSidePanelShift: true, gameMapTransformAvailable: false);
        Check(inventoryNoTransform.Mode == MapOverlayMode.Hidden && !inventoryNoTransform.FollowedGameShift,
            "Missing live map transform falls back to hiding the map");

        var map = new Poe2Live.MapUi(true, 12.5f, -3.25f, 0.5f);
        var normalCenter = MapPanelPolicy.MapCenter(1920, 1080, map, 4f, -2f);
        var followCenter = MapPanelPolicy.MapCenter(1920, 1080, map with { ShiftX = 12.5f + 240f }, 4f, -2f);
        Check(normalCenter == (1920 * 0.5f + 12.5f + 4f, 1080 * 0.5f - 3.25f - 20f - 2f) &&
              followCenter.X - normalCenter.X == 240f && followCenter.Y == normalCenter.Y,
            "Map center applies only the game MapUi shift (no hidden panel offset or double shift)");

        // Other panels: Stash, Vendor and both-side combinations hide by default; only pure side
        // panels are eligible for the experimental live-transform follow.
        foreach (var side in new[]
                 {
                     GamePanelKind.Stash, GamePanelKind.Vendor,
                     GamePanelKind.Inventory | GamePanelKind.Stash,
                     GamePanelKind.Inventory | GamePanelKind.Vendor,
                 })
        {
            var hidden = MapPanelPolicy.Decide(true, false, side);
            Check(hidden.Mode == MapOverlayMode.Hidden && hidden.MapSuppressed && hidden.BlockingPanels == side,
                $"Side panel {side} hides map by default");
            var followed = MapPanelPolicy.Decide(true, false, side, true, true);
            Check(followed.Mode == MapOverlayMode.Map && followed.FollowedGameShift,
                $"Side panel {side} supports experimental game-shift follow");
        }
        foreach (var fullscreen in new[]
                 {
                     GamePanelKind.RitualRewards, GamePanelKind.Runeforge,
                     GamePanelKind.CurrencyExchange,
                     GamePanelKind.Inventory | GamePanelKind.CurrencyExchange,
                     GamePanelKind.RitualRewards | GamePanelKind.Stash,
                 })
        {
            var hidden = MapPanelPolicy.Decide(true, false, fullscreen, true, true);
            Check(hidden.Mode == MapOverlayMode.Hidden && !hidden.FollowedGameShift &&
                  hidden.BlockingPanels == fullscreen,
                $"Fullscreen/conflicting panel {fullscreen} always hides map");
        }
        Check(MapPanelPolicy.Decide(true, false, GamePanelKind.RitualRewards | GamePanelKind.Inventory, true, true)
                .Mode == MapOverlayMode.Hidden,
            "Conflicting fullscreen + side panel cannot follow side-panel shift");

        // Atlas takes precedence and renders its own overlay; radar map is suppressed regardless of
        // other panel flags or map visibility.
        foreach (var atlas in new[]
                 {
                     MapPanelPolicy.Decide(true, true, GamePanelKind.None),
                     MapPanelPolicy.Decide(false, true, GamePanelKind.None),
                     MapPanelPolicy.Decide(true, true, GamePanelKind.RitualRewards | GamePanelKind.Inventory, true, true),
                     MapPanelPolicy.Decide(true, false, GamePanelKind.Atlas),
                 })
        {
            Check(atlas.Mode == MapOverlayMode.Hidden && !atlas.DrawMap && !atlas.DrawWorldPaths &&
                  (atlas.BlockingPanels & GamePanelKind.Atlas) != 0 && !atlas.FollowedGameShift,
                "Atlas mode suppresses radar map while the atlas overlay remains separate");
        }

        // Close/restoration, Tab changes and panel transitions are stateless on live inputs.
        var openPanels = GamePanelKind.None;
        Check(MapPanelPolicy.Decide(true, false, openPanels).Mode == MapOverlayMode.Map, "Restored map after close");
        openPanels |= GamePanelKind.RitualRewards;
        Check(MapPanelPolicy.Decide(true, false, openPanels).Mode == MapOverlayMode.Hidden, "Ritual opened");
        openPanels = GamePanelState.None.Without(GamePanelKind.RitualRewards).OpenPanels | GamePanelKind.Inventory;
        Check(MapPanelPolicy.Decide(true, false, openPanels).Mode == MapOverlayMode.Hidden, "Transition Ritual to Inventory");
        openPanels = GamePanelKind.None;
        Check(MapPanelPolicy.Decide(true, false, openPanels).Mode == MapOverlayMode.Map, "Inventory closed restores map");
        openPanels = GamePanelKind.Inventory;
        Check(MapPanelPolicy.Decide(false, false, openPanels).Mode == MapOverlayMode.WorldPaths, "Tab closed switches to world paths");
        Check(MapPanelPolicy.Decide(true, false, openPanels).Mode == MapOverlayMode.Hidden, "Tab reopened with panel still open hides map");
        openPanels = GamePanelKind.None; // area change clears cached panel state
        Check(MapPanelPolicy.Decide(true, false, openPanels).Mode == MapOverlayMode.Map, "Area change restores clean map visibility");
        Check(new RadarSettings().ExperimentalFollowPanelMapShift == false,
            "Experimental panel shift follow defaults off");
    }
}
