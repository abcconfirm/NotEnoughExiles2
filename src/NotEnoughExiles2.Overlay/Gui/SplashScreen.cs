using System.Runtime.InteropServices;
using NotEnoughExiles2.Overlay.Native;
using Vortice.WIC;

namespace NotEnoughExiles2.Overlay.Gui;

/// <summary>Shows the embedded picture in the middle of the main screen for two seconds while the overlay loads.
/// It never takes focus or clicks and never delays the start.</summary>
public static class SplashScreen
{
    private const int DurationMs = 2000;

    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    public static void Show(bool hideFromCapture) =>
        new Thread(() =>
        {
            try { Run(hideFromCapture); }
            catch (Exception ex) { Console.Error.WriteLine($"Splash screen skipped: {ex.Message}"); }
        }) { IsBackground = true, Name = $"{RuntimeIdentity.Name}.Splash" }.Start();

    /// <summary>The picture as premultiplied BGRA, or null when it cannot be read.</summary>
    public static (byte[] Bgra, int W, int H)? Decode()
    {
        using var stream = typeof(SplashScreen).Assembly.GetManifestResourceStream("splash.gif");
        if (stream == null) return null;
        using var factory = new IWICImagingFactory();
        return AtlasIconCache.Decode(factory, stream) is { } d ? (d.Bgra, d.W, d.H) : null;
    }

    private static void Run(bool hideFromCapture)
    {
        if (Decode() is not { } image) return;
        var hwnd = OverlayNative.CreateWindowExW(
            OverlayNative.WS_EX_LAYERED | OverlayNative.WS_EX_TOPMOST | OverlayNative.WS_EX_TRANSPARENT |
            OverlayNative.WS_EX_NOACTIVATE | OverlayNative.WS_EX_TOOLWINDOW,
            "Static", RuntimeIdentity.Name, OverlayNative.WS_POPUP, 0, 0, image.W, image.H, 0, 0, 0, 0);
        if (hwnd == 0) return;
        try
        {
            // Rather no splash than one on a stream that should not show the overlay.
            if (hideFromCapture && !OverlayNative.SetWindowDisplayAffinity(hwnd, OverlayNative.WDA_EXCLUDEFROMCAPTURE)) return;
            if (!Paint(hwnd, image.Bgra, image.W, image.H)) return;
            OverlayNative.SetWindowPos(hwnd, OverlayNative.HWND_TOPMOST, 0, 0, 0, 0, OverlayNative.SWP_NOMOVE |
                OverlayNative.SWP_NOSIZE | OverlayNative.SWP_NOACTIVATE | OverlayNative.SWP_SHOWWINDOW);
            var end = Environment.TickCount64 + DurationMs;
            while (Environment.TickCount64 < end)
            {
                while (OverlayNative.PeekMessageW(out var msg, 0, 0, 0, OverlayNative.PM_REMOVE))
                    OverlayNative.DispatchMessageW(ref msg);
                Thread.Sleep(15);
            }
        }
        finally { OverlayNative.DestroyWindow(hwnd); }
    }

    private static bool Paint(nint hwnd, byte[] bgra, int w, int h)
    {
        var dc = OverlayNative.CreateCompatibleDC(0);
        var info = new OverlayNative.BITMAPINFO
        {
            bmiHeader = new OverlayNative.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<OverlayNative.BITMAPINFOHEADER>(),
                biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32, biCompression = OverlayNative.BI_RGB,
            },
        };
        var bitmap = OverlayNative.CreateDIBSection(dc, ref info, OverlayNative.DIB_RGB_COLORS, out var bits, 0, 0);
        if (bitmap == 0) { OverlayNative.DeleteDC(dc); return false; }
        Marshal.Copy(bgra, 0, bits, bgra.Length);
        var previous = OverlayNative.SelectObject(dc, bitmap);
        var position = new OverlayNative.POINT { X = (GetSystemMetrics(0) - w) / 2, Y = (GetSystemMetrics(1) - h) / 2 };
        var size = new OverlayNative.SIZE { cx = w, cy = h };
        var source = new OverlayNative.POINT();
        var blend = new OverlayNative.BLENDFUNCTION { SourceConstantAlpha = 255, AlphaFormat = OverlayNative.AC_SRC_ALPHA };
        var painted = OverlayNative.UpdateLayeredWindow(hwnd, 0, ref position, ref size, dc, ref source, 0, ref blend, OverlayNative.ULW_ALPHA);
        OverlayNative.SelectObject(dc, previous);
        OverlayNative.DeleteObject(bitmap);
        OverlayNative.DeleteDC(dc);
        return painted;
    }
}
