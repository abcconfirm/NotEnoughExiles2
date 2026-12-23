using System.Runtime.InteropServices;
using NotEnoughExiles2.Overlay.Native;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace NotEnoughExiles2.Overlay;

/// <summary>
/// Transparent, click-through, always-on-top overlay window with per-pixel alpha. Renders
/// via Direct2D into a DIB-section-backed memory DC, then pushes the result to the layered
/// window via <c>UpdateLayeredWindow</c> with <c>ULW_ALPHA</c>. Every pixel can be drawn at
/// arbitrary alpha 0-255 and composites correctly with PoE underneath.
///
/// <para>Replaces the old chroma-key (LWA_COLORKEY) approach which couldn't represent
/// partial transparency — pixels were either 100% opaque or exactly-magenta-keyed-out, with
/// nothing in between, so any low-alpha draw produced "near magenta" pixels that rendered
/// as solid pink.</para>
/// </summary>
public sealed class OverlayWindow : IDisposable
{
    /// <summary>
    /// Compatibility shim for renderer code that used to clear with a chroma key. With
    /// per-pixel alpha we clear with fully-transparent black instead.
    /// </summary>
    public static readonly Color4 ChromaKey = new(0f, 0f, 0f, 0f);

    private nint _hwnd;
    private nint _hInstance;
    private OverlayNative.WndProc _wndProcDelegate = null!;
    private bool _captureHidden, _captureApplied, _captureAppliedHidden;

    // Click-through state. The window is created WS_EX_TRANSPARENT (clicks pass through to PoE).
    // RadarApp flips this only while the cursor is over a panel collapse control.
    // WS_EX_NOACTIVATE is set permanently so a captured click never steals focus from PoE.
    private bool _clickThrough = true;

    /// <summary>
    /// Raised on WM_LBUTTONDOWN with the click's CLIENT coordinates (x, y). The window only
    /// receives this message while it is NOT click-through (see <see cref="SetClickThrough"/>),
    /// i.e. only while the cursor is over a clickable overlay region. Purely local UI — nothing
    /// is ever sent to the game.
    /// </summary>
    public Action<int, int>? OnClientClick;

    private const uint WmTrayCallback = OverlayNative.WM_APP + 1;
    private const uint MenuExitId = 1, MenuSettingsId = 2;
    /// <summary>Raised when the user picks the settings entry in the tray menu.</summary>
    public Action? OnOpenSettings;
    private bool _trayAdded;

    private ID2D1Factory? _d2dFactory;
    private IDWriteFactory? _dwriteFactory;
    private ID2D1DCRenderTarget? _renderTarget;

    // GPU path (default): D3D11 → DXGI composition swapchain → DirectComposition visual;
    // Direct2D renders into the swapchain backbuffer through an ID2D1DeviceContext.
    // The old DIB/UpdateLayeredWindow path remains as an automatic fallback if any GPU step fails.
    public bool IsGpu { get; private set; }
    public int TargetGeneration { get; private set; }
    private ID3D11Device? _d3dDevice;
    private ID3D11DeviceContext? _d3dContext;
    private Vortice.DXGI.IDXGIDevice? _dxgiDevice;
    private Vortice.DXGI.IDXGIFactory2? _dxgiFactory;
    private Vortice.DXGI.IDXGISwapChain1? _swapChain;
    private ID2D1Device? _d2dDevice;
    private ID2D1DeviceContext? _d2dContext;
    private ID2D1Bitmap1? _targetBitmap;
    private IDCompositionDesktopDevice? _dcompDevice;
    private IDCompositionTarget? _dcompTarget;
    private IDCompositionVisual? _dcompVisual;

    // GDI plumbing for the fallback DIB-backed compositor.
    private nint _memDC;
    private nint _dibSection;
    private nint _dibSectionPrev; // previously-selected object in memDC

    public int Width { get; private set; }
    public int Height { get; private set; }
    public int OriginX { get; private set; }
    public int OriginY { get; private set; }
    public float LastPresentMs { get; private set; }
    public bool IsValid => _hwnd != 0 && (IsGpu ? _d2dContext != null : _renderTarget != null);

    /// <summary>The overlay's window handle (for client-coord conversion of the cursor, etc.).</summary>
    public nint Handle => _hwnd;

    /// <summary>
    /// The render target. Same shape as before (ID2D1RenderTarget) but backed by the DIB
    /// section instead of an HWND. Renderer code doesn't have to change.
    /// </summary>
    public ID2D1RenderTarget RenderTarget => IsGpu ? _d2dContext! : _renderTarget!;
    public IDWriteFactory DWriteFactory => _dwriteFactory!;

    private bool _preferGpu;
    private int _initialWidth = 800, _initialHeight = 600;

    private OverlayWindow() { }

    public static OverlayWindow Create(bool preferGpu = true, int initialWidth = 800, int initialHeight = 600)
    {
        var ow = new OverlayWindow
        {
            _preferGpu = preferGpu,
            _initialWidth = initialWidth > 0 ? initialWidth : 800,
            _initialHeight = initialHeight > 0 ? initialHeight : 600,
        };
        ow.Initialize();
        return ow;
    }

    private void Initialize()
    {
        _hInstance = OverlayNative.GetModuleHandleW(null);
        _wndProcDelegate = WndProc;
        RegisterWindowClass();
        _dwriteFactory = DWrite.DWriteCreateFactory<IDWriteFactory>(Vortice.DirectWrite.FactoryType.Shared);

        // Try the GPU-backed transparent composition window first when enabled. If D3D11/DXGI/DComp
        // is unavailable (RDP, old driver, restricted session), recreate the window with the legacy
        // WS_EX_LAYERED style and use the DIB/UpdateLayeredWindow renderer.
        if (_preferGpu)
        {
            _hwnd = CreateOverlayHwnd(gpu: true);
            if (!TryInitializeGpu())
            {
                if (_hwnd != 0) { OverlayNative.DestroyWindow(_hwnd); _hwnd = 0; }
                _hwnd = CreateOverlayHwnd(gpu: false);
                InitializeDirect2D();
            }
        }
        else
        {
            _hwnd = CreateOverlayHwnd(gpu: false);
            InitializeDirect2D();
        }
        ApplyCaptureAffinity();
        OverlayNative.ShowWindow(_hwnd, OverlayNative.SW_SHOW);
        AddTrayIcon();
    }

    /// <summary>Exclude this window from screen capture (WDA_EXCLUDEFROMCAPTURE).</summary>
    public void SetCaptureHidden(bool hidden)
    {
        _captureHidden = hidden;
        ApplyCaptureAffinity();
    }

    private void ApplyCaptureAffinity()
    {
        if (_hwnd == 0 || _captureApplied && _captureAppliedHidden == _captureHidden) return;
        _captureApplied = true;
        _captureAppliedHidden = _captureHidden;
        if (!OverlayNative.SetWindowDisplayAffinity(_hwnd,
                _captureHidden ? OverlayNative.WDA_EXCLUDEFROMCAPTURE : OverlayNative.WDA_NONE))
            Console.Error.WriteLine($"Hide on stream unavailable for overlay window (Windows 10 2004 or newer required; error {Marshal.GetLastPInvokeError()}).");
    }

    /// <summary>Add a system-tray icon so users have an obvious way to quit (right-click → Exit).</summary>
    private void AddTrayIcon()
    {
        var nid = new OverlayNative.NOTIFYICONDATAW
        {
            cbSize           = (uint)Marshal.SizeOf<OverlayNative.NOTIFYICONDATAW>(),
            hWnd             = _hwnd,
            uID              = 1,
            uFlags           = OverlayNative.NIF_MESSAGE | OverlayNative.NIF_ICON | OverlayNative.NIF_TIP,
            uCallbackMessage = WmTrayCallback,
            hIcon            = OverlayNative.LoadIconW(0, OverlayNative.IDI_APPLICATION),
            szTip            = $"{RuntimeIdentity.Name} — click for settings or Exit",
            szInfo           = "",
            szInfoTitle      = "",
        };
        _trayAdded = OverlayNative.Shell_NotifyIconW(OverlayNative.NIM_ADD, ref nid);
    }

    private void RemoveTrayIcon()
    {
        if (!_trayAdded) return;
        var nid = new OverlayNative.NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<OverlayNative.NOTIFYICONDATAW>(),
            hWnd = _hwnd, uID = 1, szTip = "", szInfo = "", szInfoTitle = "",
        };
        OverlayNative.Shell_NotifyIconW(OverlayNative.NIM_DELETE, ref nid);
        _trayAdded = false;
    }

    private void ShowTrayMenu()
    {
        var menu = OverlayNative.CreatePopupMenu();
        if (menu == 0) return;
        OverlayNative.AppendMenuW(menu, OverlayNative.MF_STRING, MenuSettingsId, "Open settings");
        OverlayNative.AppendMenuW(menu, OverlayNative.MF_STRING, MenuExitId, $"Exit {RuntimeIdentity.Name}");
        OverlayNative.GetCursorPos(out var pt);
        OverlayNative.SetForegroundWindow(_hwnd); // standard tray-menu idiom so it dismisses correctly
        var cmd = OverlayNative.TrackPopupMenu(menu,
            OverlayNative.TPM_RIGHTBUTTON | OverlayNative.TPM_RETURNCMD, pt.X, pt.Y, 0, _hwnd, 0);
        OverlayNative.DestroyMenu(menu);
        if (cmd == (int)MenuExitId) OverlayNative.PostQuitMessage(0);
        else if (cmd == (int)MenuSettingsId) OnOpenSettings?.Invoke();
    }

    private unsafe void RegisterWindowClass()
    {
        var className = RuntimeIdentity.WindowClass + "\0";
        fixed (char* pName = className)
        {
            var wc = new OverlayNative.WNDCLASSEXW
            {
                cbSize        = (uint)Marshal.SizeOf<OverlayNative.WNDCLASSEXW>(),
                style         = OverlayNative.CS_HREDRAW | OverlayNative.CS_VREDRAW,
                lpfnWndProc   = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
                hInstance     = _hInstance,
                lpszClassName = (nint)pName,
            };
            OverlayNative.RegisterClassExW(&wc);
        }
    }

    private nint CreateOverlayHwnd(bool gpu)
    {
        // A GPU (WS_EX_NOREDIRECTIONBITMAP) window is not skipped by cross-process hit-testing
        // from WS_EX_TRANSPARENT / WM_NCHITTEST alone. Keeping WS_EX_LAYERED + LWA_ALPHA alongside
        // NOREDIRECTIONBITMAP makes it genuinely click-through to other processes while
        // DirectComposition still renders the swapchain content (verified at 64x64 DComp test).
        var exStyle = OverlayNative.WS_EX_TOPMOST
                    | OverlayNative.WS_EX_TRANSPARENT
                    | (gpu
                        ? OverlayNative.WS_EX_NOREDIRECTIONBITMAP | OverlayNative.WS_EX_LAYERED
                        : OverlayNative.WS_EX_LAYERED)
                    | OverlayNative.WS_EX_NOACTIVATE
                    | OverlayNative.WS_EX_TOOLWINDOW;

        // Created hidden; ShowWindow runs after the renderer target (GPU or fallback) is ready.
        _hwnd = OverlayNative.CreateWindowExW(
            exStyle,
            RuntimeIdentity.WindowClass,
            RuntimeIdentity.Name,
            OverlayNative.WS_POPUP,
            0, 0, _initialWidth, _initialHeight,
            0, 0, _hInstance, 0);

        if (_hwnd == 0)
            throw new InvalidOperationException("CreateWindowExW failed");
        if (gpu)
            OverlayNative.SetLayeredWindowAttributes(_hwnd, 0, 255, OverlayNative.LWA_ALPHA);
        return _hwnd;
    }

    // ── GPU path: D3D11 + DXGI composition swapchain + DirectComposition + Direct2D device context ──

    private bool TryInitializeGpu()
    {
        try
        {
            var levels = new[]
            {
                Vortice.Direct3D.FeatureLevel.Level_11_0,
                Vortice.Direct3D.FeatureLevel.Level_10_1,
                Vortice.Direct3D.FeatureLevel.Level_10_0,
            };
            _d3dDevice = D3D11.D3D11CreateDevice(DriverType.Hardware, DeviceCreationFlags.BgraSupport, levels);
            _d3dContext = _d3dDevice.ImmediateContext;
            _dxgiDevice = _d3dDevice.QueryInterface<Vortice.DXGI.IDXGIDevice>();
            using (var dxgi1 = _dxgiDevice.QueryInterface<Vortice.DXGI.IDXGIDevice1>())
                dxgi1.SetMaximumFrameLatency(1);
            _dxgiFactory = Vortice.DXGI.DXGI.CreateDXGIFactory2<Vortice.DXGI.IDXGIFactory2>(false);
            _d2dDevice = D2D1.D2D1CreateDevice(_dxgiDevice, null);
            using var dcompBase = DComp.DCompositionCreateDevice3<IDCompositionDevice>(_dxgiDevice);
            _dcompDevice = dcompBase.QueryInterface<IDCompositionDesktopDevice>();
            if (_dcompDevice == null) throw new InvalidOperationException("DCompositionCreateDevice3 failed");

            var hr = _dcompDevice.CreateTargetForHwnd(_hwnd, true, out _dcompTarget);
            if (hr.Failure || _dcompTarget == null)
                throw new InvalidOperationException($"CreateTargetForHwnd failed: {hr.Description}");
            _dcompVisual = _dcompDevice.CreateVisual();
            hr = _dcompTarget.SetRoot(_dcompVisual);
            if (hr.Failure) throw new InvalidOperationException($"SetRoot failed: {hr.Description}");

            IsGpu = true;
            CreateGpuBackBuffer(_initialWidth, _initialHeight);
            Console.WriteLine("Overlay renderer: GPU (Direct3D 11 + Direct2D + DirectComposition)");
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"GPU overlay init failed, using layered-window fallback: {ex.Message}");
            DisposeGpu();
            IsGpu = false;
            return false;
        }
    }

    private void CreateGpuBackBuffer(int width, int height)
    {
        // Resize in place when possible: replacing a swapchain that is already bound to a live
        // DirectComposition visual can leave the compositor on a slow path. ResizeBuffers keeps
        // the same swapchain/visual; fall back to a full recreate only if the in-place resize fails.
        if (_swapChain != null && _d2dContext != null)
        {
            try
            {
                _d2dContext.Target = null!;
                _targetBitmap?.Dispose(); _targetBitmap = null;
                _d3dContext?.Flush();
                var rr = _swapChain.ResizeBuffers(GpuBufferCount, (uint)width, (uint)height,
                    Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DXGI.SwapChainFlags.None);
                if (rr.Success)
                {
                    BindGpuTarget(width, height);
                    return;
                }
            }
            catch { /* fall through to recreate */ }
        }

        // Drop the old swapchain/context before creating the replacement.
        _d2dContext?.Dispose(); _d2dContext = null;
        _targetBitmap?.Dispose(); _targetBitmap = null;
        _swapChain?.Dispose(); _swapChain = null;

        var desc = new Vortice.DXGI.SwapChainDescription1
        {
            Width = (uint)width,
            Height = (uint)height,
            Format = Vortice.DXGI.Format.B8G8R8A8_UNorm,
            Stereo = false,
            SampleDescription = new Vortice.DXGI.SampleDescription(1, 0),
            BufferUsage = Vortice.DXGI.Usage.RenderTargetOutput,
            BufferCount = GpuBufferCount,
            Scaling = Vortice.DXGI.Scaling.Stretch,
            SwapEffect = Vortice.DXGI.SwapEffect.FlipSequential,
            AlphaMode = Vortice.DXGI.AlphaMode.Premultiplied,
            Flags = Vortice.DXGI.SwapChainFlags.None,
        };
        _swapChain = _dxgiFactory!.CreateSwapChainForComposition(_d3dDevice!, desc, null);
        BindGpuTarget(width, height);
        if (_dcompVisual != null)
        {
            _dcompVisual.SetContent(_swapChain);
            _dcompDevice?.Commit();
        }
    }

    private const uint GpuBufferCount = 3;

    private void BindGpuTarget(int width, int height)
    {
        using var surface = _swapChain!.GetBuffer<Vortice.DXGI.IDXGISurface>(0);
        _d2dContext ??= _d2dDevice!.CreateDeviceContext(DeviceContextOptions.None);
        _d2dContext.SetDpi(96f, 96f);
        // Target bitmaps created from an existing DXGI surface must be Target | CannotDraw;
        // Target alone is rejected by Direct2D with E_INVALIDARG.
        var props = new BitmapProperties1(
            new PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
            96f, 96f, BitmapOptions.Target | BitmapOptions.CannotDraw);
        _targetBitmap = _d2dContext.CreateBitmapFromDxgiSurface(surface, props);
        _d2dContext.Target = _targetBitmap;

        Width = width;
        Height = height;
        TargetGeneration++;
    }

    private void DisposeGpu()
    {
        _d2dContext?.Dispose(); _d2dContext = null;
        _targetBitmap?.Dispose(); _targetBitmap = null;
        _dcompVisual?.Dispose(); _dcompVisual = null;
        _dcompTarget?.Dispose(); _dcompTarget = null;
        _dcompDevice?.Dispose(); _dcompDevice = null;
        _swapChain?.Dispose(); _swapChain = null;
        _d2dDevice?.Dispose(); _d2dDevice = null;
        _dxgiFactory?.Dispose(); _dxgiFactory = null;
        _dxgiDevice?.Dispose(); _dxgiDevice = null;
        _d3dContext?.Dispose(); _d3dContext = null;
        _d3dDevice?.Dispose(); _d3dDevice = null;
    }

    private void InitializeDirect2D()
    {
        _d2dFactory = D2D1.D2D1CreateFactory<ID2D1Factory>(Vortice.Direct2D1.FactoryType.SingleThreaded);

        // ID2D1DCRenderTarget renders into whatever DC we BindDC to each frame.
        var rtProps = new RenderTargetProperties(
            RenderTargetType.Default,
            new PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
            96, 96, RenderTargetUsage.None, Vortice.Direct2D1.FeatureLevel.Default);
        _renderTarget = _d2dFactory.CreateDCRenderTarget(rtProps);

        AllocateBackingBitmap(_initialWidth, _initialHeight);
    }

    /// <summary>
    /// (Re)allocate the GPU swapchain or fallback DIB section at the given size. Called on first
    /// init and whenever the game window resizes.
    /// </summary>
    private void AllocateBackingBitmap(int width, int height)
    {
        if (IsGpu)
        {
            CreateGpuBackBuffer(width, height);
            return;
        }

        FreeBackingBitmap();

        var screenDC = OverlayNative.GetDC(0);
        try
        {
            _memDC = OverlayNative.CreateCompatibleDC(screenDC);

            var bmi = new OverlayNative.BITMAPINFO
            {
                bmiHeader = new OverlayNative.BITMAPINFOHEADER
                {
                    biSize        = (uint)Marshal.SizeOf<OverlayNative.BITMAPINFOHEADER>(),
                    biWidth       = width,
                    biHeight      = -height,        // top-down DIB so D2D and Win32 agree on Y
                    biPlanes      = 1,
                    biBitCount    = 32,
                    biCompression = OverlayNative.BI_RGB,
                },
            };
            _dibSection = OverlayNative.CreateDIBSection(_memDC, ref bmi, OverlayNative.DIB_RGB_COLORS, out _, 0, 0);
            if (_dibSection == 0) throw new InvalidOperationException("CreateDIBSection failed");

            _dibSectionPrev = OverlayNative.SelectObject(_memDC, _dibSection);

            _renderTarget!.BindDC(_memDC, new Vortice.RawRect(0, 0, width, height));
        }
        finally
        {
            OverlayNative.ReleaseDC(0, screenDC);
        }

        Width  = width;
        Height = height;
    }

    private void FreeBackingBitmap()
    {
        if (_memDC != 0 && _dibSectionPrev != 0)
        {
            OverlayNative.SelectObject(_memDC, _dibSectionPrev);
            _dibSectionPrev = 0;
        }
        if (_dibSection != 0) { OverlayNative.DeleteObject(_dibSection); _dibSection = 0; }
        if (_memDC != 0)      { OverlayNative.DeleteDC(_memDC);          _memDC = 0; }
    }

    /// <summary>
    /// Push the latest D2D render to the screen. GPU path: Present the composition swapchain and
    /// commit the DirectComposition visual (no full-window GDI copy). Fallback path:
    /// UpdateLayeredWindow with per-pixel alpha on the DIB.
    /// </summary>
    public void Present()
    {
        var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        if (IsGpu)
        {
            if (_hwnd == 0 || _swapChain == null || _d2dContext == null) return;
            try
            {
                // Present updates the composition visual's swapchain content directly.
                // Calling IDCompositionDevice.Commit() here stalls for tens of ms per frame on
                // large swapchains; Commit is only needed after changing visual properties
                // (initial SetContent / resize), not for every Present.
                _swapChain.Present(0, Vortice.DXGI.PresentFlags.None);
            }
            finally
            {
                LastPresentMs = (float)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            }
            return;
        }

        if (_hwnd == 0 || _memDC == 0) return;

        OverlayNative.GdiFlush();
        var screenDC = OverlayNative.GetDC(0);
        try
        {
            var dstPos = new OverlayNative.POINT { X = OriginX, Y = OriginY };
            var size   = new OverlayNative.SIZE  { cx = Width,  cy = Height };
            var srcPos = new OverlayNative.POINT { X = 0,       Y = 0 };
            var blend  = new OverlayNative.BLENDFUNCTION
            {
                BlendOp             = OverlayNative.AC_SRC_OVER,
                BlendFlags          = 0,
                SourceConstantAlpha = 255,
                AlphaFormat         = OverlayNative.AC_SRC_ALPHA,
            };

            OverlayNative.UpdateLayeredWindow(
                _hwnd, screenDC, ref dstPos, ref size,
                _memDC, ref srcPos, 0, ref blend, OverlayNative.ULW_ALPHA);
        }
        finally
        {
            OverlayNative.ReleaseDC(0, screenDC);
            LastPresentMs = (float)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        }
    }

    /// <summary>Track the PoE window's screen rect; resize backing target/window if changed.</summary>
    public bool TrackGameWindow(nint gameHwnd)
    {
        if (gameHwnd == 0) return false;
        if (!OverlayNative.GetWindowRect(gameHwnd, out var rect)) return false;

        var w = rect.Right  - rect.Left;
        var h = rect.Bottom - rect.Top;
        if (w <= 0 || h <= 0) return false;

        if (rect.Left != OriginX || rect.Top != OriginY || w != Width || h != Height)
        {
            if (w != Width || h != Height) AllocateBackingBitmap(w, h);
            OriginX = rect.Left;
            OriginY = rect.Top;
            if (IsGpu)
                OverlayNative.MoveWindow(_hwnd, rect.Left, rect.Top, w, h, false);
            // Fallback path communicates position via UpdateLayeredWindow's pptDst.
        }

        return true;
    }

    /// <summary>
    /// Toggle whether the overlay is click-through. When <paramref name="value"/> is true (default
    /// state) the window has <c>WS_EX_TRANSPARENT</c> and all clicks fall through to PoE; when false
    /// the window captures clicks (and receives <c>WM_LBUTTONDOWN</c>). <c>WS_EX_NOACTIVATE</c> stays
    /// set throughout, so capturing a click never steals keyboard focus from the game. Only touches
    /// this window's own ex-style — no input is ever sent to the game. No-ops when unchanged so we
    /// don't call SetWindowLongPtr every frame.
    /// </summary>
    public void SetClickThrough(bool value)
    {
        if (value == _clickThrough || _hwnd == 0) return;
        _clickThrough = value;

        var ex = (uint)OverlayNative.GetWindowLongPtrW(_hwnd, OverlayNative.GWL_EXSTYLE);
        ex = value
            ? ex | OverlayNative.WS_EX_TRANSPARENT
            : ex & ~OverlayNative.WS_EX_TRANSPARENT;
        OverlayNative.SetWindowLongPtrW(_hwnd, OverlayNative.GWL_EXSTYLE, (nint)ex);
    }

    public bool PumpMessages()
    {
        while (OverlayNative.PeekMessageW(out var msg, 0, 0, 0, OverlayNative.PM_REMOVE))
        {
            if (msg.message == OverlayNative.WM_QUIT) return false;
            OverlayNative.TranslateMessage(ref msg);
            OverlayNative.DispatchMessageW(ref msg);
        }
        return true;
    }

    private nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        // Non-layered (DirectComposition) windows are NOT skipped by hit-testing just because of
        // WS_EX_TRANSPARENT. Without WM_NCHITTEST returning HTTRANSPARENT the full-window overlay
        // swallows every click on the desktop/game. Keep it click-through unless the cursor is
        // over a visible panel control (RadarApp flips _clickThrough off only there).
        if (msg == OverlayNative.WM_NCHITTEST)
            return _clickThrough ? OverlayNative.HTTRANSPARENT : OverlayNative.HTCLIENT;
        if (msg == OverlayNative.WM_MOUSEACTIVATE)
            return OverlayNative.MA_NOACTIVATE;

        if (msg == WmTrayCallback)
        {
            var ev = (uint)(lParam & 0xFFFF);
            if (ev is OverlayNative.WM_RBUTTONUP or OverlayNative.WM_LBUTTONUP) ShowTrayMenu();
            return 0;
        }
        if (msg == OverlayNative.WM_LBUTTONDOWN)
        {
            // Only delivered while NOT click-through (cursor is over a clickable overlay region).
            // lParam packs client coords: low word = x, high word = y (both signed 16-bit).
            var x = (short)(lParam & 0xFFFF);
            var y = (short)((lParam >> 16) & 0xFFFF);
            OnClientClick?.Invoke(x, y);
            return 0;
        }
        if (msg == OverlayNative.WM_ENDSESSION && wParam != 0)
            Program.LogLifecycle("Windows shutdown");
        if (msg == OverlayNative.WM_DESTROY)
        {
            OverlayNative.PostQuitMessage(0);
            return 0;
        }
        return OverlayNative.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        RemoveTrayIcon();
        DisposeGpu();
        _renderTarget?.Dispose();
        _dwriteFactory?.Dispose();
        _d2dFactory?.Dispose();
        FreeBackingBitmap();
        if (_hwnd != 0)
        {
            OverlayNative.DestroyWindow(_hwnd);
            _hwnd = 0;
        }
    }
}
