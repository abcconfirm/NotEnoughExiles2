using System.Net.Http.Json;
using System.Text.Json;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Web;

internal static class HotkeyTests
{
    public static void Run(Action<bool, string> check)
    {
        var defaults = new HotkeySettings();
        check(HotkeySettings.VirtualKey(defaults.AddTarget) == 0x75 &&
              HotkeySettings.VirtualKey(defaults.ClearTargets) == 0x76 &&
              HotkeySettings.VirtualKey(defaults.Quit) == 0x78 &&
              HotkeySettings.VirtualKey(defaults.AtlasPick) == 0x79 &&
              HotkeySettings.VirtualKey(defaults.SettingsWindow) == 0x7B,
            "Default hotkeys give F6, F7, F9, F10 and F12");
        check(HotkeySettings.VirtualKey(" f6 ") == 0x75 && HotkeySettings.VirtualKey("numpad3") == 0x63 &&
              HotkeySettings.VirtualKey("pageup") == 0x21 && HotkeySettings.VirtualKey("None") == 0 &&
              HotkeySettings.VirtualKey("f12") == 0x7B,
            "Lower case and spaces work, F1-F12 are accepted and None is zero");
        check(HotkeySettings.TryValidate(new HotkeySettings { AddTarget = "Bogus" }, "F5", out var cleaned) &&
              cleaned.AddTarget == "F6", "Unknown key name returns to its default");
        check(!HotkeySettings.TryValidate(new HotkeySettings { AddTarget = "F8", ClearTargets = " f8 " }, "F5", out _),
            "Two actions on the same key are rejected");
        check(HotkeySettings.TryValidate(new HotkeySettings { ToggleDrawing = "home" }, "F5", out var toggles) &&
              toggles is { ToggleDrawing: "Home", TogglePrices: "None" } &&
              !HotkeySettings.TryValidate(new HotkeySettings { TogglePrices = "F6" }, "F5", out _),
            "Toggle keys are off by default and may not reuse another key");
        check(!HotkeySettings.TryValidate(new HotkeySettings { AddTarget = "F1" }, "F1", out _),
            "A hotkey that equals the Expedition key is rejected");
        check(!HotkeySettings.TryValidate(new HotkeySettings { AddTarget = "Pause" }, "Pause", out _),
            "Changing the Expedition key to a used hotkey is rejected");
        check(HotkeySettings.TryValidate(new HotkeySettings { AddTarget = "None", ClearTargets = "None" }, "F5", out var none) &&
              none.AddTarget == "None" && none.ClearTargets == "None", "None may be used more than once");
        var old = JsonSerializer.Deserialize<RadarSettings>("""{"fpsCap":45}""", JsonSerializerOptions.Web)!;
        check(HotkeySettings.TryValidate(old.Hotkeys, old.Expedition.CalculateHotkey, out var loaded) &&
              loaded.AddTarget == "F6" && loaded.ClearTargets == "F7" && loaded.Quit == "F9" &&
              loaded.AtlasPick == "F10" && loaded.SettingsWindow == "F12",
            "Old JSON without hotkeys gives defaults");
        var conflicting = JsonSerializer.Deserialize<RadarSettings>(
            """{"hotkeys":{"addTarget":"F8","clearTargets":"F8"}}""", JsonSerializerOptions.Web)!;
        check(!HotkeySettings.TryValidate(conflicting.Hotkeys, conflicting.Expedition.CalculateHotkey, out var reset) &&
              reset.AddTarget == "F6" && reset.ClearTargets == "F7",
            "A conflicting loaded hotkey file falls back to defaults");
        check(!new RadarSettings().HideFromCapture, "Hide on stream defaults off");

        using var api = new ApiServer(() => null!, new RadarSettings(), () => [], _ => { }, () => { }, null!, null!, null!, () => [], () => []);
        api.Start();
        using var http = new HttpClient();
        var settings = http.GetFromJsonAsync<JsonElement>(api.Address + "api/settings").GetAwaiter().GetResult();
        check(settings.GetProperty("hotkeys").GetProperty("addTarget").GetString() == "F6" &&
              !settings.GetProperty("hideFromCapture").GetBoolean(), "Settings API exposes hotkeys and hide-from-capture");
        var rejected = http.PostAsJsonAsync(api.Address + "api/settings",
            new { hotkeys = new { addTarget = "F8", clearTargets = "F8" } }).GetAwaiter().GetResult();
        var rejectedJson = rejected.Content.ReadFromJsonAsync<JsonElement>().GetAwaiter().GetResult();
        check(rejected.IsSuccessStatusCode &&
              !rejectedJson.GetProperty("applied").EnumerateArray().Any(e => e.GetString() == "hotkeys") &&
              rejectedJson.GetProperty("settings").GetProperty("hotkeys").GetProperty("addTarget").GetString() == "F6",
            "Rejected hotkeys are not applied or listed as applied");
    }
}
