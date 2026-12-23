namespace NotEnoughExiles2.Overlay.Gui;

/// <summary>Screen rectangle in physical pixels.</summary>
public readonly record struct ScreenRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

/// <summary>One monitor's usable area (without the taskbar) and DPI scale (1.0 = 96 DPI).</summary>
public readonly record struct ScreenArea(ScreenRect Work, double Scale);

/// <summary>Placement and navigation decisions of the settings window, free of Win32 calls so they can be tested.</summary>
public static class WindowRules
{
    private const int DefaultWidth = 1100, DefaultHeight = 760;
    private const int TitleBarHeight = 32, MinVisibleTitle = 120;

    /// <summary>Where to show the window, or null when it must stay closed: an automatic open needs a
    /// monitor without the game. <paramref name="game"/> is the game's monitor index or -1.</summary>
    public static ScreenRect? Place(ScreenRect? saved, IReadOnlyList<ScreenArea> monitors, int game, bool automatic)
    {
        if (monitors.Count == 0 || (automatic && monitors.Count < 2)) return null;
        if (saved is { Width: > 0, Height: > 0 } rect)
        {
            var home = FindTitleBar(rect, monitors);
            if (home >= 0 && !(automatic && home == game)) return rect;
        }

        var target = Enumerable.Range(0, monitors.Count).Where(i => i != game)
            .OrderBy(i => game < 0 ? 0 : Distance(monitors[i].Work, monitors[game].Work))
            .DefaultIfEmpty(game).First();
        var (work, scale) = monitors[target];
        var width = Math.Min((int)(DefaultWidth * scale), work.Width);
        var height = Math.Min((int)(DefaultHeight * scale), work.Height);
        var left = work.Left + (work.Width - width) / 2;
        var top = work.Top + (work.Height - height) / 2;
        return new ScreenRect(left, top, left + width, top + height);
    }

    /// <summary>The monitor showing enough of the title bar to grab it, or -1 when the window is out of reach.</summary>
    private static int FindTitleBar(ScreenRect window, IReadOnlyList<ScreenArea> monitors)
    {
        var best = -1;
        var bestWidth = 0;
        for (var i = 0; i < monitors.Count; i++)
        {
            var (work, scale) = monitors[i];
            var visible = Math.Min(window.Right, work.Right) - Math.Max(window.Left, work.Left);
            // Maximized-looking windows may start a few pixels above the work area.
            var inside = window.Top >= work.Top - 8 && window.Top + TitleBarHeight * scale <= work.Bottom;
            if (inside && visible >= Math.Min(MinVisibleTitle * scale, window.Width) && visible > bestWidth)
                (best, bestWidth) = (i, visible);
        }
        return best;
    }

    private static long Distance(ScreenRect a, ScreenRect b)
    {
        long dx = (a.Left + a.Right - b.Left - b.Right) / 2, dy = (a.Top + a.Bottom - b.Top - b.Bottom) / 2;
        return dx * dx + dy * dy;
    }

    /// <summary>Only the local dashboard origin may load inside the window.</summary>
    public static bool IsDashboard(string? target, Uri home) =>
        Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0
        && Uri.Compare(uri, home, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    /// <summary>Links handed to the default browser: web pages only, never files or custom protocols.</summary>
    public static bool IsWebLink(string? target) =>
        Uri.TryCreate(target, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
