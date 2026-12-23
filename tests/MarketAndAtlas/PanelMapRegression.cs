using System.Runtime.InteropServices;
using NotEnoughExiles2.Core.Game;

internal static class PanelMapRegression
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    // The real reader reads only this test process's synthetic UI, with no background scan between transitions.
    private static void RitualClose()
    {
        using var process = NotEnoughExiles2.Core.ProcessHandle.AttachToProcess(Environment.ProcessId);
        var live = new Poe2Live(new NotEnoughExiles2.Core.MemoryReader(process), 0);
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

    private static void LiveLayout()
    {
        using var process = NotEnoughExiles2.Core.ProcessHandle.AttachToProcess(Environment.ProcessId);
        var reader = new NotEnoughExiles2.Core.MemoryReader(process);
        var live = new Poe2Live(reader, 0);
        var buffer = GC.AllocateArray<byte>(0x6000, pinned: true);
        var state = Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0);
        var root = state + 0x1000;
        var panel = state + 0x2000;
        var tab = state + 0x3000;
        var mini = state + 0x4000;
        const int visible = 1 << Poe2.UiElement.FlagVisibleBit;
        static void Float(nint address, float value) => Marshal.WriteInt32(address, BitConverter.SingleToInt32Bits(value));
        Marshal.WriteIntPtr(state + Poe2.InGameState.UiRoot, root);
        Marshal.WriteIntPtr(root + Poe2.ImportantUi.MapParent, panel);
        Marshal.WriteIntPtr(panel + Poe2.MapParent.LargeMapPtr, tab);
        Marshal.WriteIntPtr(panel + Poe2.MapParent.MiniMapPtr, mini);
        foreach (var el in new[] { panel, tab, mini })
        {
            Marshal.WriteIntPtr(el + Poe2.UiElement.Self, el);
            Marshal.WriteIntPtr(el + Poe2.UiElement.Parent, el == panel ? root : panel);
            Marshal.WriteInt32(el + Poe2.UiElement.Flags, visible);
            Marshal.WriteByte(el + Poe2.UiElement.ScaleIndex, 2);
            Float(el + Poe2.UiElement.LocalScaleMul, 1);
        }
        Float(tab + Poe2.MapUiElement.DefaultShift + 4, -20);
        Float(tab + Poe2.MapUiElement.Zoom, 0.5f);
        Float(panel + Poe2.UiElement.SizeH, 1600);
        const float full = 1920 / 0.675f;
        void Frame(float left, float right, float expected)
        {
            Float(panel + Poe2.UiElement.RelativePos, left);
            Float(panel + Poe2.UiElement.SizeW, full - left - right);
            var reads = reader.ReadCount;
            var map = live.ReadMap(state);
            Check(reader.ReadCount - reads <= 5 && map.IsVisible && !map.MinimapVisible,
                "Tab is recognized on the first frame without walking the UI tree");
            Check(MapPanelPolicy.TryProject(map, 1920, 1080, 0, 0, out var clip, out var center) &&
                Math.Abs(center.X - expected) < 0.1f && center.Y == 520 &&
                Math.Abs(clip.X - left * 0.675f) < 0.1f && Math.Abs(clip.X + clip.Width - (1920 - right * 0.675f)) < 0.1f,
                "Tab center and edges follow the gameplay viewport immediately");
        }
        Frame(0, 0, 960);
        Frame(0, 986, 627.225f);
        Frame(0, 0, 960);
        Frame(986, 0, 1292.775f);
        Frame(986, 986, 960);
        Frame(0, 0, 960);
        Float(tab + Poe2.MapUiElement.Shift, 25);
        Check(MapPanelPolicy.TryProject(live.ReadMap(state), 1920, 1080, 4, -2, out _, out var p) &&
            p.X == 989 && p.Y == 518, "Pan and existing Tab calibration apply once");

        Marshal.WriteInt32(tab + Poe2.UiElement.Flags, 0);
        Float(mini + Poe2.MapUiElement.Zoom, 1.25f);
        Float(mini + Poe2.UiElement.SizeW, 402);
        Float(mini + Poe2.UiElement.SizeH, 402);
        Float(mini + Poe2.UiElement.RelativePos + 4, 10);
        foreach (var x in new[] { 2433f, 10f })
        {
            Float(mini + Poe2.UiElement.RelativePos, x);
            var map = live.ReadMap(state);
            Check(!map.IsVisible && map.MinimapVisible && map.Zoom == 1.25f &&
                MapPanelPolicy.TryProject(map, 2560, 1440, 77, 42, out var clip, out var center) &&
                Math.Abs(clip.Width - 361.8f) < 0.1f && Math.Abs(center.X - (x + 201) * 0.9f) < 0.1f &&
                Math.Abs(center.Y - 189.9f) < 0.1f, "Both corners use minimap geometry and zoom, independent of Tab");
        }
        Marshal.WriteInt32(panel + Poe2.UiElement.Flags, 0);
        var hidden = live.ReadMap(state);
        Check(!hidden.MinimapVisible && hidden.Zoom == 0.5f && MapPanelPolicy.Decide(hidden, false, 0) == default,
            "Hidden parent hides both maps and routes while preserving zoom for diagnostics");
        Marshal.WriteInt32(panel + Poe2.UiElement.Flags, visible);
        Marshal.WriteIntPtr(mini + Poe2.UiElement.Parent, 0);
        Check(!live.ReadMap(state).MinimapVisible, "Detached minimap is rejected");
        Marshal.WriteInt32(tab + Poe2.UiElement.Flags, visible);
        Float(tab + Poe2.MapUiElement.Shift, float.NaN);
        Check(!live.ReadMap(state).IsVisible, "Invalid pan does not draw");
        Float(tab + Poe2.MapUiElement.Shift, 0);
        Frame(0, 0, 960);
        GC.KeepAlive(buffer);
    }

    public static void Run()
    {
        RitualClose();
        LiveLayout();
        var tab = new Poe2Live.MapUi(true, 0, 0, 0.5f, new(0, 0, 2560, 1600));
        var mini = new Poe2Live.MapUi(false, 0, 0, 0.5f, new(10, 10, 402, 402), true);
        foreach (var side in new[] { GamePanelKind.None, GamePanelKind.Inventory, GamePanelKind.Stash,
                     GamePanelKind.Vendor, GamePanelKind.Inventory | GamePanelKind.Stash })
        {
            Check(MapPanelPolicy.Decide(tab, false, side) == new MapOverlayDecision(true, false),
                "A delayed side panel flag cannot suppress Tab");
            Check(MapPanelPolicy.Decide(mini, false, side) == new MapOverlayDecision(true, side == GamePanelKind.None),
                "Keep the corner map and suppress ground routes over panels");
            foreach (var map in new[] { tab, mini, default })
            {
                Check(MapPanelPolicy.Decide(map, true, side) == default, "Atlas takes precedence");
                foreach (var shop in new[] { GamePanelKind.RitualRewards, GamePanelKind.CurrencyExchange, GamePanelKind.Runeforge })
                    Check(MapPanelPolicy.Decide(map, false, shop | side) == default, "Shops hide both maps and routes");
            }
        }
        Check(MapPanelPolicy.Decide(default, false, GamePanelKind.None) == default &&
              MapPanelPolicy.Decide(new(false, 0, 0, 1), false, GamePanelKind.None) == new MapOverlayDecision(false, true),
            "Hidden HUD suppresses routes, disabled minimap keeps ground routes");
        Check(!MapPanelPolicy.TryProject(mini with { Bounds = new(2500, 0, 402, 402) }, 2560, 1600, 0, 0, out _, out _) &&
              !MapPanelPolicy.TryProject(tab with { Zoom = float.NaN }, 2560, 1600, 0, 0, out _, out _),
            "Invalid map bounds or zoom never draw");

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
