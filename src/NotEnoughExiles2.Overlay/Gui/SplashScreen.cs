using System.Runtime.InteropServices;
using NotEnoughExiles2.Overlay.Native;
using Vortice.Mathematics;
using Vortice.WIC;

namespace NotEnoughExiles2.Overlay.Gui;

/// <summary>Fills the main screen with the embedded picture for two seconds while the overlay loads.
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

    /// <summary>The picture as premultiplied BGRA, enlarged to fill the given size. Overhanging edges are cut off.</summary>
    public static byte[] Decode(int width, int height)
    {
        using var stream = typeof(SplashScreen).Assembly.GetManifestResourceStream("splash.gif")!;
        using var factory = new IWICImagingFactory();
        using var decoder = factory.CreateDecoderFromStream(stream, DecodeOptions.CacheOnLoad);
        using var frame = decoder.GetFrame(0);
        using var converter = factory.CreateFormatConverter();
        converter.Initialize(frame, PixelFormat.Format32bppPBGRA);
        converter.GetSize(out var w, out var h);
        var scale = Math.Max((double)width / w, (double)height / h);
        int fullWidth = (int)Math.Ceiling(w * scale), fullHeight = (int)Math.Ceiling(h * scale);
        using var scaler = factory.CreateBitmapScaler();
        scaler.Initialize(converter, (uint)fullWidth, (uint)fullHeight, BitmapInterpolationMode.Fant);
        var pixels = new byte[width * height * 4];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            scaler.CopyPixels(new RectI((fullWidth - width) / 2, (fullHeight - height) / 2, width, height),
                (uint)(width * 4), (uint)pixels.Length, pinned.AddrOfPinnedObject());
        }
        finally { pinned.Free(); }
        return pixels;
    }

    private static void Run(bool hideFromCapture)
    {
        int width = GetSystemMetrics(0), height = GetSystemMetrics(1);
        var pixels = Decode(width, height);
        var hwnd = OverlayNative.CreateWindowExW(
            OverlayNative.WS_EX_LAYERED | OverlayNative.WS_EX_TOPMOST | OverlayNative.WS_EX_TRANSPARENT |
            OverlayNative.WS_EX_NOACTIVATE | OverlayNative.WS_EX_TOOLWINDOW,
            "Static", RuntimeIdentity.Name, OverlayNative.WS_POPUP, 0, 0, width, height, 0, 0, 0, 0);
        if (hwnd == 0) return;
        try
        {
            // Rather no splash than one on a stream that should not show the overlay.
            if (hideFromCapture && !OverlayNative.SetWindowDisplayAffinity(hwnd, OverlayNative.WDA_EXCLUDEFROMCAPTURE)) return;
            if (!Paint(hwnd, pixels, width, height)) return;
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
        var position = new OverlayNative.POINT();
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
