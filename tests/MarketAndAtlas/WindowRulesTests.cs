using NotEnoughExiles2.Overlay.Gui;

internal static class WindowRulesTests
{
    public static void Run(Action<bool, string> check)
    {
        ScreenArea primary = new(new(0, 0, 1920, 1040), 1), left = new(new(-2560, 0, 0, 1400), 1.5), far = new(new(-4480, 0, -2560, 1040), 1);
        ScreenArea[] one = [primary], three = [primary, far, left];
        ScreenRect onLeft = new(-2000, 100, -1100, 740), onGame = new(100, 100, 1000, 740), gone = new(9000, 100, 9900, 740);

        check(WindowRules.Place(null, one, 0, true) is null, "Settings window stays closed on a single monitor");
        check(WindowRules.Place(null, [], -1, false) is null, "No monitor, no window");
        check(WindowRules.Place(null, one, 0, false) == new ScreenRect(410, 140, 1510, 900), "Manual open centers on the only monitor");
        var auto = WindowRules.Place(null, three, 0, true);
        check(auto == new ScreenRect(-2105, 130, -455, 1270), "Automatic open picks the nearest other monitor and its DPI");
        check(WindowRules.Place(onLeft, three, 0, true) == onLeft, "Saved position is restored");
        check(WindowRules.Place(onGame, three, 0, true) == auto, "Automatic open never covers the game");
        check(WindowRules.Place(onGame, three, 0, false) == onGame, "Manual open keeps a position on the game monitor");
        check(WindowRules.Place(gone, three, 0, true) == auto, "Position on a removed monitor falls back");
        check(WindowRules.Place(onLeft with { Top = 1390, Bottom = 2000 }, three, 0, true) == auto, "Title bar below the screen falls back");
        check(WindowRules.Place(new(-100, 50, 900, 700), three, 0, false) is { Left: -100 }, "A window across two monitors is kept");
        check(WindowRules.Place(null, [primary, new(new(1920, 0, 2720, 560), 1)], 0, true) == new ScreenRect(1920, 0, 2720, 560),
            "Default size is clamped to a small monitor");

        var home = new Uri("http://localhost:7777/");
        foreach (var ok in new[] { "http://localhost:7777/", "http://localhost:7777/api/icons?x=1", "HTTP://LOCALHOST:7777/" })
            check(WindowRules.IsDashboard(ok, home), "Dashboard address allowed: " + ok);
        foreach (var bad in new[] { "http://localhost:7778/", "https://localhost:7777/", "http://localhost.example.com:7777/",
                     "http://localhost:7777@example.com/", "http://user@localhost:7777/", "file:///C:/x.html", "about:blank", "", null })
            check(!WindowRules.IsDashboard(bad, home), "Foreign address blocked: " + bad);
        check(WindowRules.IsWebLink("https://example.com/releases") && !WindowRules.IsWebLink("file:///C:/x.exe")
            && !WindowRules.IsWebLink("ms-settings:display") && !WindowRules.IsWebLink("x.exe"), "Only web links reach the browser");
    }
}
