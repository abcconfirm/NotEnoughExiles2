using System.Runtime.InteropServices;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;

internal static class PanelMapRegression
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    // The real reader reads only this test process's synthetic UI, with no background scan between transitions.
    private static void RitualClose()
    {
        using var process = POE2Radar.Core.ProcessHandle.AttachToProcess(Environment.ProcessId);
        var live = new Poe2Live(new POE2Radar.Core.MemoryReader(process), 0);
        var buffer = GC.AllocateArray<byte>(0x5000, pinned: true);
        var state = Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0);
        var root = state + 0x1000;
        var panel = state + 0x2000;
        var title = state + 0x3000;
        var grid = state + 0x4000;
        Marshal.WriteIntPtr(state + Poe2.InGameState.UiRoot, root);
        const int visible = 1 << Poe2.UiElement.FlagVisibleBit;
        foreach (var element in new[] { panel, title, grid })
        {
            Marshal.WriteIntPtr(element + Poe2.UiElement.Self, element);
            Marshal.WriteIntPtr(element + Poe2.UiElement.Parent, element == panel ? root : panel);
            Marshal.WriteInt32(element + Poe2.UiElement.Flags, visible);
        }
        Marshal.Copy("Favours".ToCharArray(), 0, title + Poe2.UiElement.Text, 7);
        Marshal.WriteInt32(title + Poe2.UiElement.Text + 0x10, 7);
        bool Open() => live.IsRewardPanelSignatureLive(title, state);
        Check(!Open(), "HUD title alone must not block the map");
        Marshal.WriteIntPtr(panel + Poe2.Ritual.RewardGrid, grid);
        Check(Open(), "Attached visible Favours grid blocks the map");
        Marshal.WriteInt32(grid + Poe2.UiElement.Flags, 0);
        Check(!Open(), "Hidden grid releases the map even while the title remains visible");
        Marshal.WriteInt32(grid + Poe2.UiElement.Flags, visible);
        Marshal.WriteIntPtr(panel + Poe2.UiElement.Parent, 0);
        Check(!Open(), "Detached shop releases the map even with visible flags");
        Marshal.WriteIntPtr(panel + Poe2.UiElement.Parent, root);
        Check(Open(), "Reopened shop is recognized immediately");
        GC.KeepAlive(buffer);
    }

    public static void Run()
    {
        RitualClose();
        // Normal Tab map (no panels) still draws the full map bundle; closed Tab keeps world paths.
        var normal = MapPanelPolicy.Decide(mapVisible: true, atlasOpen: false, GamePanelKind.None);
        Check(normal.Mode == MapOverlayMode.Map && normal.DrawMap && !normal.DrawWorldPaths &&
              normal.BlockingPanels == GamePanelKind.None && !normal.FollowedGameShift,
            "Normal Tab map draws map layers without suppression");
        var mapClosed = MapPanelPolicy.Decide(mapVisible: false, atlasOpen: false, GamePanelKind.None);
        Check(mapClosed.Mode == MapOverlayMode.WorldPaths && mapClosed.DrawWorldPaths && !mapClosed.DrawMap &&
              !mapClosed.MapSuppressed,
            "Closed Tab map keeps the existing world-path fallback");

        // Every blocking shop/panel hides map layers with Tab open AND world navigation paths with Tab closed.
        foreach (var panel in new[]
                 {
                     GamePanelKind.Inventory, GamePanelKind.Stash, GamePanelKind.Vendor,
                     GamePanelKind.RitualRewards, GamePanelKind.Runeforge, GamePanelKind.CurrencyExchange,
                     GamePanelKind.Inventory | GamePanelKind.Stash,
                     GamePanelKind.Inventory | GamePanelKind.Vendor,
                     GamePanelKind.RitualRewards | GamePanelKind.Inventory,
                     GamePanelKind.CurrencyExchange | GamePanelKind.Stash,
                 })
        {
            var tabOpen = MapPanelPolicy.Decide(true, false, panel);
            Check(tabOpen.Mode == MapOverlayMode.Hidden && !tabOpen.DrawMap && !tabOpen.DrawWorldPaths &&
                  tabOpen.MapSuppressed && tabOpen.BlockingPanels == panel && !tabOpen.FollowedGameShift,
                $"Panel {panel} + open Tab hides map layers");
            var tabClosed = MapPanelPolicy.Decide(false, false, panel);
            Check(tabClosed.Mode == MapOverlayMode.Hidden && !tabClosed.DrawMap && !tabClosed.DrawWorldPaths &&
                  tabClosed.MapSuppressed && tabClosed.BlockingPanels == panel && !tabClosed.FollowedGameShift,
                $"Panel {panel} + closed Tab hides world navigation paths");
            // Closing the panel immediately restores the normal map/path layer for either Tab state.
            Check(MapPanelPolicy.Decide(true, false, GamePanelKind.None).Mode == MapOverlayMode.Map,
                $"Panel {panel} close restores open-Tab map");
            Check(MapPanelPolicy.Decide(false, false, GamePanelKind.None).Mode == MapOverlayMode.WorldPaths,
                $"Panel {panel} close restores closed-Tab world paths");
        }

        // Experimental side-panel alignment: off by default, valid live transform only, Tab map only.
        var map = new Poe2Live.MapUi(true, 12.5f, -3.25f, 0.5f);
        Check(MapPanelPolicy.HasMapTransform(map), "Valid live MapUi exposes a map transform");
        Check(!MapPanelPolicy.HasMapTransform(default) &&
              !MapPanelPolicy.HasMapTransform(new Poe2Live.MapUi(true, 0f, 0f, 0f)) &&
              !MapPanelPolicy.HasMapTransform(map with { Zoom = float.NaN }) &&
              !MapPanelPolicy.HasMapTransform(map with { Zoom = float.PositiveInfinity }) &&
              !MapPanelPolicy.HasMapTransform(map with { ShiftX = float.NaN }) &&
              !MapPanelPolicy.HasMapTransform(map with { ShiftY = float.NegativeInfinity }),
            "Missing or non-finite map transforms fail validation");
        Check(new RadarSettings().ExperimentalFollowPanelMapShift == false,
            "Experimental panel shift follow defaults off");

        foreach (var side in new[]
                 {
                     GamePanelKind.Inventory, GamePanelKind.Stash, GamePanelKind.Vendor,
                     GamePanelKind.Inventory | GamePanelKind.Stash,
                     GamePanelKind.Inventory | GamePanelKind.Vendor,
                 })
        {
            var defaultHidden = MapPanelPolicy.Decide(true, false, side, false, true);
            Check(defaultHidden.Mode == MapOverlayMode.Hidden && defaultHidden.MapSuppressed &&
                  defaultHidden.BlockingPanels == side && !defaultHidden.FollowedGameShift,
                $"Side panel {side} hides map by default even with a live transform");
            var followed = MapPanelPolicy.Decide(true, false, side, true, true);
            Check(followed.Mode == MapOverlayMode.Map && followed.DrawMap && followed.FollowedGameShift &&
                  followed.BlockingPanels == side,
                $"Side panel {side} supports experimental game-shift follow for the open Tab map");
            var missingTransform = MapPanelPolicy.Decide(true, false, side, true, false);
            Check(missingTransform.Mode == MapOverlayMode.Hidden && missingTransform.MapSuppressed &&
                  !missingTransform.FollowedGameShift,
                $"Side panel {side} falls back to hiding when the map transform is absent");
            var closedTab = MapPanelPolicy.Decide(false, false, side, true, true);
            Check(closedTab.Mode == MapOverlayMode.Hidden && closedTab.MapSuppressed &&
                  !closedTab.FollowedGameShift,
                $"Side panel {side} hides world paths with Tab closed even when follow is enabled");
        }
        foreach (var fullscreen in new[]
                 {
                     GamePanelKind.RitualRewards, GamePanelKind.Runeforge, GamePanelKind.CurrencyExchange,
                     GamePanelKind.Inventory | GamePanelKind.CurrencyExchange,
                     GamePanelKind.RitualRewards | GamePanelKind.Stash,
                     GamePanelKind.Runeforge | GamePanelKind.Vendor,
                 })
        {
            foreach (var mapVisible in new[] { true, false })
            {
                var hidden = MapPanelPolicy.Decide(mapVisible, false, fullscreen, true, true);
                Check(hidden.Mode == MapOverlayMode.Hidden && !hidden.FollowedGameShift &&
                      hidden.BlockingPanels == fullscreen && hidden.MapSuppressed,
                    $"Fullscreen/conflicting panel {fullscreen} (Tab visible={mapVisible}) always hides and never follows");
            }
        }

        // MapCenter applies only the game MapUi shift (no hidden panel offset or double shift).
        var normalCenter = MapPanelPolicy.MapCenter(1920, 1080, map, 4f, -2f);
        var followCenter = MapPanelPolicy.MapCenter(1920, 1080, map with { ShiftX = 12.5f + 240f }, 4f, -2f);
        Check(normalCenter == (1920 * 0.5f + 12.5f + 4f, 1080 * 0.5f - 3.25f - 20f - 2f) &&
              followCenter.X - normalCenter.X == 240f && followCenter.Y == normalCenter.Y,
            "Map center applies only the game MapUi shift (no hidden panel offset or double shift)");

        // Atlas takes precedence and renders its own overlay; radar map/paths are suppressed regardless
        // of Tab visibility, other panel flags, experimental follow, or transform availability.
        foreach (var atlas in new[]
                 {
                     MapPanelPolicy.Decide(true, true, GamePanelKind.None),
                     MapPanelPolicy.Decide(false, true, GamePanelKind.None),
                     MapPanelPolicy.Decide(true, true, GamePanelKind.None, false, false),
                     MapPanelPolicy.Decide(true, true, GamePanelKind.RitualRewards | GamePanelKind.Inventory, true, true),
                     MapPanelPolicy.Decide(false, true, GamePanelKind.Inventory, true, true),
                     MapPanelPolicy.Decide(true, false, GamePanelKind.Atlas, true, true),
                     MapPanelPolicy.Decide(false, false, GamePanelKind.Atlas | GamePanelKind.Inventory, true, true),
                 })
        {
            Check(atlas.Mode == MapOverlayMode.Hidden && !atlas.DrawMap && !atlas.DrawWorldPaths &&
                  (atlas.BlockingPanels & GamePanelKind.Atlas) != 0 && !atlas.FollowedGameShift,
                "Atlas mode suppresses radar map layers while the atlas overlay remains separate");
        }

        // Repeated panel transitions are stateless on live inputs: opening, switching, both sides,
        // Tab toggling and closing always settle to the expected layer with no stale suppression.
        var state = GamePanelKind.None;
        for (var cycle = 0; cycle < 3; cycle++)
        {
            var visible = true;
            Check(MapPanelPolicy.Decide(visible, false, state).Mode == MapOverlayMode.Map, "Cycle start clean map");
            state |= GamePanelKind.Inventory;
            Check(MapPanelPolicy.Decide(visible, false, state).Mode == MapOverlayMode.Hidden, "Inventory opened");
            Check(MapPanelPolicy.Decide(!visible, false, state).Mode == MapOverlayMode.Hidden,
                "Tab closed with Inventory hides world paths");
            Check(MapPanelPolicy.Decide(visible, false, state, true, true).Mode == MapOverlayMode.Map,
                "Experimental follow applies with valid transform and open Tab");
            state &= ~GamePanelKind.Inventory;
            Check(MapPanelPolicy.Decide(visible, false, state).Mode == MapOverlayMode.Map,
                "Inventory closed restores map");
            state |= GamePanelKind.Stash | GamePanelKind.Vendor;
            Check(MapPanelPolicy.Decide(visible, false, state).Mode == MapOverlayMode.Hidden &&
                  MapPanelPolicy.Decide(visible, false, state, true, true).Mode == MapOverlayMode.Map,
                "Both side panels hide by default and can follow only experimentally");
            state &= ~(GamePanelKind.Stash | GamePanelKind.Vendor);
            state |= GamePanelKind.RitualRewards;
            Check(MapPanelPolicy.Decide(visible, false, state).Mode == MapOverlayMode.Hidden &&
                  MapPanelPolicy.Decide(!visible, false, state).Mode == MapOverlayMode.Hidden,
                "Ritual rewards hides map and world paths");
            state = GamePanelState.None.Without(GamePanelKind.RitualRewards).OpenPanels | GamePanelKind.Runeforge;
            Check(MapPanelPolicy.Decide(visible, false, state).Mode == MapOverlayMode.Hidden &&
                  MapPanelPolicy.Decide(visible, false, state, true, true).Mode == MapOverlayMode.Hidden,
                "Transition Ritual to Runeforge stays hidden and never follows");
            state = GamePanelKind.CurrencyExchange;
            Check(MapPanelPolicy.Decide(!visible, false, state).Mode == MapOverlayMode.Hidden,
                "Exchange hides closed-Tab paths");
            state = GamePanelKind.None;
            Check(MapPanelPolicy.Decide(visible, false, state).Mode == MapOverlayMode.Map &&
                  MapPanelPolicy.Decide(!visible, false, state).Mode == MapOverlayMode.WorldPaths,
                "Exchange close restores map/world paths");
        }
        // Final state: world paths normal after all panels closed.
        Check(MapPanelPolicy.Decide(false, false, GamePanelKind.None).Mode == MapOverlayMode.WorldPaths,
            "All panels closed restores normal world paths");

        // Panel detection is independent of optional item features; the lightweight label gate only
        // decides whether the heavier slot scan is needed.
        Check(MapPanelPolicy.ShouldScanOpenPanels(itemFeaturesEnabled: false, potentialItemPanel: true) &&
              MapPanelPolicy.ShouldScanOpenPanels(itemFeaturesEnabled: true, potentialItemPanel: false) &&
              !MapPanelPolicy.ShouldScanOpenPanels(false, false),
            "Feature-off panel detection still scans potential panel labels and skips unrelated UI");
        Check(UiItemPanelClassifier.Classify(["Purchase Items"], 40, 50, 400, 500, 30, 1920, 1080) == UiItemPanelKind.Npc &&
              UiItemPanelClassifier.Classify(["Stash"], 40, 50, 400, 500, 30, 1920, 1080) == UiItemPanelKind.Stash &&
              UiItemPanelClassifier.Classify(["Inventory"], 1250, 850, 40, 40, 1, 1920, 1080, inventoryGrid: true) ==
              UiItemPanelKind.Inventory &&
              UiItemPanelClassifier.Classify(["Purchase Items", "Tribute:"], 40, 50, 400, 500, 30, 1920, 1080) ==
              UiItemPanelKind.Unknown,
            "Existing panel classifier detects vendor/stash/inventory labels independently of feature toggles");
    }
}
