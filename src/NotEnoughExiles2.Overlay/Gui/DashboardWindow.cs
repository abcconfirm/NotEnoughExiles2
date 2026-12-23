using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Native;

namespace NotEnoughExiles2.Overlay.Gui;

/// <summary>
/// The settings window: an ordinary desktop window that hosts the local dashboard through WebView2.
/// Closing requests overlay shutdown. F12 hides the window without leaving the session.
/// Without a usable WebView2 runtime the dashboard opens in the default browser instead.
/// </summary>
public sealed class DashboardWindow : IDisposable
{
    private enum Command { AutoOpen, Open, Toggle, Hide, Quit }

    private const uint WmCommand = OverlayNative.WM_APP + 1, WmDispatch = OverlayNative.WM_APP + 2;
    private const int MinWidth = 700, MinHeight = 500;
    private static readonly Color Background = Color.FromArgb(0x15, 0x17, 0x1B); // --bg of the dashboard

    private readonly RadarSettings _settings;
    private readonly Uri _home;
    private readonly string _dataFolder;
    private readonly Func<nint> _gameWindow;
    private readonly Action _requestShutdown;
    private readonly OverlayNative.WndProc _wndProc;
    private readonly object _gate = new();

    // Guarded by _gate; shared with the caller threads.
    private Thread? _thread;
    private nint _hwnd;
    private bool _unavailable, _disposed;

    // GUI thread only.
    private CoreWebView2Controller? _controller;
    private Dispatcher? _dispatcher;
    private Command _pending;
    private ScreenRect _bounds;
    private bool _placed, _placing, _reload;
    private long _hiddenAt;
    private nint _captureHwnd;
    private bool _captureHidden, _captureApplied, _captureAppliedHidden;

    public DashboardWindow(RadarSettings settings, string url, string dataFolder, Func<nint> gameWindow, Action requestShutdown)
    {
        _settings = settings;
        _home = new Uri(url);
        _dataFolder = dataFolder;
        _gameWindow = gameWindow;
        _requestShutdown = requestShutdown;
        _wndProc = WndProc;
    }

    /// <summary>Show without taking focus, and only on a monitor that does not hold the game.</summary>
    public void AutoOpen() => Request(Command.AutoOpen);

    /// <summary>Show and focus.</summary>
    public void Open() => Request(Command.Open);

    /// <summary>Hide the window if the user can see it, otherwise show and focus it.</summary>
    public void Toggle() => Request(Command.Toggle);

    private void Request(Command command)
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (!_unavailable)
            {
                if (_hwnd != 0) PostMessageW(_hwnd, WmCommand, (nuint)command, 0);
                else if (_thread is not { IsAlive: true })
                {
                    _thread = new Thread(() => Run(command)) { IsBackground = true, Name = $"{RuntimeIdentity.Name}.Gui" };
                    _thread.SetApartmentState(ApartmentState.STA);
                    _thread.Start();
                }
                return;
            }
        }
        if (command != Command.AutoOpen) OpenExternal(_home.AbsoluteUri);
    }

    public void Dispose()
    {
        Thread? thread;
        lock (_gate)
        {
            _disposed = true;
            thread = _thread;
            if (_hwnd != 0) PostMessageW(_hwnd, WmCommand, (nuint)Command.Quit, 0);
        }
        thread?.Join(3000);
    }

    private void Run(Command first)
    {
        nint hwnd = 0;
        try
        {
            // The rest of the process is DPI-unaware; only this thread's window needs sharp scaling.
            SetThreadDpiAwarenessContext(PerMonitorAwareV2);
            _pending = first;
            _placed = false;
            if (first == Command.AutoOpen && FindPlace(automatic: true) is null) return;
            hwnd = CreateHidden();
            lock (_gate)
            {
                if (_disposed) return;
                _hwnd = hwnd;
            }
            ApplyCaptureAffinity(hwnd);
            _dispatcher = new Dispatcher(hwnd);
            SynchronizationContext.SetSynchronizationContext(_dispatcher);
            _ = StartBrowserAsync(hwnd);
            while (GetMessageW(out var msg, 0, 0, 0) > 0)
            {
                OverlayNative.TranslateMessage(ref msg);
                OverlayNative.DispatchMessageW(ref msg);
            }
        }
        catch (Exception ex) { FallBack(ex); }
        finally
        {
            lock (_gate) { _hwnd = 0; _captureHwnd = 0; _captureApplied = false; }
            CloseBrowser();
            if (hwnd != 0) OverlayNative.DestroyWindow(hwnd); // no-op after a normal quit
            UnregisterClassW(ClassName, OverlayNative.GetModuleHandleW(null));
        }
    }

    private static string ClassName => RuntimeIdentity.WindowClass + "w";

    private unsafe nint CreateHidden()
    {
        var instance = OverlayNative.GetModuleHandleW(null);
        fixed (char* name = ClassName)
        {
            var wc = new OverlayNative.WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<OverlayNative.WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = instance,
                hIcon = OverlayNative.LoadIconW(0, OverlayNative.IDI_APPLICATION), // same neutral icon as the tray
                hCursor = LoadCursorW(0, IdcArrow),
                hbrBackground = CreateSolidBrush(ColorRef(Background)), // the class owns and frees the brush
                lpszClassName = (nint)name,
            };
            OverlayNative.RegisterClassExW(&wc);
        }
        var hwnd = OverlayNative.CreateWindowExW(0, ClassName, RuntimeIdentity.Name, WsOverlappedWindow | WsClipChildren,
            0, 0, MinWidth, MinHeight, 0, 0, instance, 0);
        if (hwnd == 0) throw new InvalidOperationException($"window creation failed ({Marshal.GetLastPInvokeError()})");
        int dark = 1, caption = (int)ColorRef(Background);
        DwmSetWindowAttribute(hwnd, DwmDarkMode, ref dark, sizeof(int));
        DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref caption, sizeof(int)); // Windows 11; ignored before
        return hwnd;
    }

    /// <summary>Exclude this window from screen capture (WDA_EXCLUDEFROMCAPTURE).</summary>
    public void SetCaptureHidden(bool hidden)
    {
        nint hwnd;
        lock (_gate)
        {
            _captureHidden = hidden;
            hwnd = _hwnd;
        }
        ApplyCaptureAffinity(hwnd);
    }

    private void ApplyCaptureAffinity(nint hwnd)
    {
        if (hwnd == 0) return;
        bool hidden;
        lock (_gate)
        {
            hidden = _captureHidden;
            if (_captureHwnd == hwnd && _captureApplied && _captureAppliedHidden == hidden) return;
            _captureHwnd = hwnd;
            _captureApplied = true;
            _captureAppliedHidden = hidden;
        }
        if (!OverlayNative.SetWindowDisplayAffinity(hwnd,
                hidden ? OverlayNative.WDA_EXCLUDEFROMCAPTURE : OverlayNative.WDA_NONE))
            Console.Error.WriteLine($"Hide on stream unavailable for settings window (Windows 10 2004 or newer required; error {Marshal.GetLastPInvokeError()}).");
    }

    private async Task StartBrowserAsync(nint hwnd)
    {
        try
        {
            CoreWebView2Environment.GetAvailableBrowserVersionString(); // throws when the runtime is missing
            var environment = await CoreWebView2Environment.CreateAsync(null, _dataFolder);
            var controller = await environment.CreateCoreWebView2ControllerAsync(hwnd);
            if (_hwnd != hwnd) { controller.Close(); return; } // quit while starting
            _controller = controller;
            controller.DefaultBackgroundColor = Background;
            controller.AcceleratorKeyPressed += OnAcceleratorKey;

            var web = controller.CoreWebView2;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreBrowserAcceleratorKeysEnabled = false;
            web.Settings.IsStatusBarEnabled = false;
            web.Settings.IsZoomControlEnabled = false;
            web.Settings.IsPinchZoomEnabled = false;
            web.Settings.IsSwipeNavigationEnabled = false;
            web.Settings.IsGeneralAutofillEnabled = false;
            web.Settings.IsPasswordAutosaveEnabled = false;
            web.NavigationStarting += (_, e) =>
            {
                if (WindowRules.IsDashboard(e.Uri, _home)) return;
                e.Cancel = true;
                if (e.IsUserInitiated) OpenExternal(e.Uri);
            };
            web.FrameNavigationStarting += (_, e) => e.Cancel = !WindowRules.IsDashboard(e.Uri, _home);
            web.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (e.IsUserInitiated) OpenExternal(e.Uri);
            };
            web.NavigationCompleted += (_, e) =>
                _reload = !e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled;
            web.ProcessFailed += (_, e) =>
            {
                // A dead browser ends this window; the next request starts a new one.
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                    PostMessageW(hwnd, WmCommand, (nuint)Command.Quit, 0);
                else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                    _dispatcher?.Post(_ => _controller?.CoreWebView2.Reload(), null);
            };
            web.Navigate(_home.AbsoluteUri);
            Show(activate: _pending != Command.AutoOpen);
        }
        catch (Exception ex) when (_hwnd == hwnd)
        {
            FallBack(ex);
            OverlayNative.DestroyWindow(hwnd);
        }
        catch { /* quitting while the browser was still starting */ }
    }

    /// <summary>Give up on the window for this run and use the default browser as before.</summary>
    private void FallBack(Exception ex)
    {
        lock (_gate) _unavailable = true;
        Console.Error.WriteLine($"Settings window unavailable ({ex.Message.ReplaceLineEndings(" ").Trim()}); F12 opens {_home} in the browser.");
        if (_pending != Command.AutoOpen) OpenExternal(_home.AbsoluteUri);
    }

    private static void OpenExternal(string uri)
    {
        if (!WindowRules.IsWebLink(uri)) return;
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { Console.Error.WriteLine($"Opening the browser failed: {ex.Message}"); }
    }

    private void Show(bool activate)
    {
        var hwnd = _hwnd;
        if (_controller is null || hwnd == 0) return;
        if (!OverlayNative.IsWindowVisible(hwnd) && !IsZoomed(hwnd))
        {
            if (FindPlace(automatic: !activate) is not { } place) return;
            _placing = true;
            OverlayNative.SetWindowPos(hwnd, 0, place.Left, place.Top, place.Width, place.Height,
                OverlayNative.SWP_NOZORDER | OverlayNative.SWP_NOACTIVATE);
            _placing = false;
            _bounds = place;
            var maximize = !_placed && _settings.GuiWindow is { Maximized: true };
            _placed = true;
            if (maximize && activate) OverlayNative.ShowWindow(hwnd, SwMaximize);
            else if (maximize) MaximizeInactive(hwnd, place);
        }
        _controller.IsVisible = true;
        if (_reload) _controller.CoreWebView2.Navigate(_home.AbsoluteUri);
        if (IsIconic(hwnd)) OverlayNative.ShowWindow(hwnd, activate ? SwRestore : SwShowNoActivate);
        else OverlayNative.ShowWindow(hwnd, activate ? OverlayNative.SW_SHOW : SwShowNa);
        ResizeBrowser();
        if (!activate) return;
        // Windows may refuse focus to a background process, so raise the window visibly in any case.
        const uint keep = OverlayNative.SWP_NOMOVE | OverlayNative.SWP_NOSIZE | OverlayNative.SWP_NOACTIVATE;
        OverlayNative.SetWindowPos(hwnd, OverlayNative.HWND_TOPMOST, 0, 0, 0, 0, keep);
        OverlayNative.SetWindowPos(hwnd, HwndNoTopmost, 0, 0, 0, 0, keep);
        OverlayNative.SetForegroundWindow(hwnd);
    }

    /// <summary>SW_MAXIMIZE always activates the window, so set the maximized state by hand.</summary>
    private static void MaximizeInactive(nint hwnd, ScreenRect normal)
    {
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(hwnd, MonitorDefaultToNearest), ref info)) return;
        var style = OverlayNative.GetWindowLongPtrW(hwnd, OverlayNative.GWL_STYLE);
        OverlayNative.SetWindowLongPtrW(hwnd, OverlayNative.GWL_STYLE, style | (nint)OverlayNative.WS_MAXIMIZE);
        // A maximized window's sizing border hangs over the monitor edge.
        var dpi = GetDpiForWindow(hwnd);
        int border = GetSystemMetricsForDpi(SmCxSizeFrame, dpi) + GetSystemMetricsForDpi(SmCxPaddedBorder, dpi);
        var work = info.Work;
        OverlayNative.SetWindowPos(hwnd, 0, work.Left - border, work.Top - border,
            work.Right - work.Left + 2 * border, work.Bottom - work.Top + 2 * border,
            OverlayNative.SWP_NOZORDER | OverlayNative.SWP_NOACTIVATE | SwpFrameChanged);
        // Tell Windows the size to return to. Its coordinates start at the work area, not at the monitor edge.
        int dx = info.Monitor.Left - work.Left, dy = info.Monitor.Top - work.Top;
        var state = new Placement
        {
            Length = (uint)Marshal.SizeOf<Placement>(), ShowCommand = OverlayNative.SW_HIDE, // not shown yet
            Normal = new OverlayNative.RECT { Left = normal.Left + dx, Top = normal.Top + dy, Right = normal.Right + dx, Bottom = normal.Bottom + dy },
        };
        SetWindowPlacement(hwnd, ref state);
    }

    private void Hide()
    {
        SavePlacement();
        OverlayNative.ShowWindow(_hwnd, OverlayNative.SW_HIDE);
        if (_controller != null) _controller.IsVisible = false; // stops rendering and throttles the page
        _hiddenAt = Environment.TickCount64;
    }

    private void Quit(nint hwnd)
    {
        SavePlacement();
        lock (_gate) _hwnd = 0;
        CloseBrowser();
        OverlayNative.DestroyWindow(hwnd);
    }

    private void CloseBrowser()
    {
        var controller = _controller;
        _controller = null; // closing sends window messages that must no longer reach it
        try { controller?.Close(); }
        catch (Exception ex) when (ex is COMException or InvalidOperationException) { /* browser already gone */ }
    }

    private ScreenRect? FindPlace(bool automatic)
    {
        var handles = new List<nint>();
        var areas = new List<ScreenArea>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(monitor, ref info)) return true;
            var scale = GetDpiForMonitor(monitor, 0, out var dpi, out var _) == 0 ? dpi / 96.0 : 1;
            handles.Add(monitor);
            areas.Add(new ScreenArea(ToRect(info.Work), scale));
            return true;
        }, 0);
        var game = _gameWindow();
        var gameMonitor = game == 0 ? -1 : handles.IndexOf(MonitorFromWindow(game, MonitorDefaultToNearest));
        ScreenRect? saved = _settings.GuiWindow is { } s
            ? new ScreenRect(s.X, s.Y, s.X + s.Width, s.Y + s.Height) : null;
        return WindowRules.Place(saved, areas, gameMonitor, automatic);
    }

    private void SavePlacement()
    {
        if (!_placed || _hwnd == 0 || !OverlayNative.IsWindowVisible(_hwnd)) return;
        var current = new GuiWindowSettings(_bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, IsZoomed(_hwnd));
        if (current == _settings.GuiWindow) return;
        _settings.GuiWindow = current;
        _settings.Save();
    }

    private bool IsOnTop(nint hwnd)
    {
        OverlayNative.GetWindowRect(hwnd, out var r);
        var center = new OverlayNative.POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
        return GetAncestor(WindowFromPoint(center), GaRoot) == hwnd;
    }

    private void Execute(nint hwnd, Command command)
    {
        if (command == Command.Quit) { Quit(hwnd); return; }
        if (_controller is null) // still starting; the finished start shows the window
        {
            if (command is Command.Open or Command.Toggle) _pending = Command.Open;
            return;
        }
        switch (command)
        {
            case Command.Hide: Hide(); break;
            case Command.Toggle when OverlayNative.IsWindowVisible(hwnd) && !IsIconic(hwnd) && IsOnTop(hwnd): Hide(); break;
            // The F12 press that just hid the focused window is also seen by the overlay's hotkey poll.
            case Command.Toggle when Environment.TickCount64 - _hiddenAt < 400: break;
            default: Show(activate: command != Command.AutoOpen); break;
        }
    }

    private void OnAcceleratorKey(object? sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
    {
        if (e.VirtualKey != VkF12 || e.KeyEventKind != CoreWebView2KeyEventKind.KeyDown) return;
        e.Handled = true;
        if (e.PhysicalKeyStatus.WasKeyDown == 0) PostMessageW(_hwnd, WmCommand, (nuint)Command.Hide, 0);
    }

    private void ResizeBrowser()
    {
        if (_controller is null || !GetClientRect(_hwnd, out var r)) return;
        _controller.Bounds = new Rectangle(0, 0, r.Right, r.Bottom);
    }

    private nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        try
        {
            switch (msg)
            {
                case WmCommand: Execute(hwnd, (Command)wParam); return 0;
                case WmDispatch: _dispatcher?.Drain(); return 0;
                case WmClose: _requestShutdown(); return 0;
                case WmSetFocus: _controller?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); return 0;
                case WmMove or OverlayNative.WM_SIZE:
                    if (_placed && !_placing && OverlayNative.IsWindowVisible(hwnd) && !IsIconic(hwnd) && !IsZoomed(hwnd)
                        && OverlayNative.GetWindowRect(hwnd, out var r)) _bounds = ToRect(r);
                    if (_controller is null) break;
                    if (msg == WmMove) _controller.NotifyParentWindowPositionChanged();
                    else if (wParam == SizeMinimized) _controller.IsVisible = false;
                    else { _controller.IsVisible = OverlayNative.IsWindowVisible(hwnd); ResizeBrowser(); }
                    break;
                case WmExitSizeMove: SavePlacement(); return 0;
                case WmGetMinMaxInfo:
                    var scale = GetDpiForWindow(hwnd) / 96.0;
                    Marshal.WriteInt32(lParam, MinTrackOffset, (int)(MinWidth * scale));
                    Marshal.WriteInt32(lParam, MinTrackOffset + 4, (int)(MinHeight * scale));
                    return 0;
                case WmDpiChanged:
                    if (_placing) return 0; // Place already chose a size for the new monitor
                    var to = Marshal.PtrToStructure<OverlayNative.RECT>(lParam);
                    OverlayNative.SetWindowPos(hwnd, 0, to.Left, to.Top, to.Right - to.Left, to.Bottom - to.Top,
                        OverlayNative.SWP_NOZORDER | OverlayNative.SWP_NOACTIVATE);
                    return 0;
                case OverlayNative.WM_DESTROY: OverlayNative.PostQuitMessage(0); return 0;
            }
        }
        catch (Exception ex)
        {
            // An exception must never cross into native code: that would end the whole process.
            Console.Error.WriteLine($"Settings window error: {ex.Message}");
        }
        return OverlayNative.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private static ScreenRect ToRect(OverlayNative.RECT r) => new(r.Left, r.Top, r.Right, r.Bottom);
    private static uint ColorRef(Color c) => (uint)(c.R | c.G << 8 | c.B << 16);

    /// <summary>Runs await continuations on the GUI thread through its message loop.</summary>
    private sealed class Dispatcher(nint hwnd) : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state)
        {
            _queue.Enqueue((d, state));
            PostMessageW(hwnd, WmDispatch, 0, 0);
        }

        public void Drain()
        {
            while (_queue.TryDequeue(out var work)) work.Callback(work.State);
        }
    }

    private const uint WsOverlappedWindow = 0x00CF0000, WsClipChildren = 0x02000000;
    private const uint WmMove = 0x0003, WmSetFocus = 0x0007, WmClose = 0x0010, WmGetMinMaxInfo = 0x0024,
        WmExitSizeMove = 0x0232, WmDpiChanged = 0x02E0;
    private const int SwMaximize = 3, SwShowNoActivate = 4, SwShowNa = 8, SwRestore = 9;
    private const nuint SizeMinimized = 1;
    private const int SmCxSizeFrame = 32, SmCxPaddedBorder = 92;
    private const uint SwpFrameChanged = 0x0020;
    private const int MinTrackOffset = 24; // MINMAXINFO.ptMinTrackSize
    private const uint VkF12 = 0x7B, GaRoot = 2, MonitorDefaultToNearest = 2, DwmDarkMode = 20, DwmCaptionColor = 35;
    private static readonly nint HwndNoTopmost = -2, PerMonitorAwareV2 = -4, IdcArrow = 32512;

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public uint Size; public OverlayNative.RECT Monitor, Work; public uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public uint Length, Flags, ShowCommand;
        public OverlayNative.POINT Minimized, Maximized;
        public OverlayNative.RECT Normal;
    }

    private delegate bool MonitorProc(nint monitor, nint hdc, nint rect, nint data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorProc callback, nint data);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("user32.dll")] private static extern bool SetWindowPlacement(nint hwnd, ref Placement placement);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] private static extern int GetMessageW(out OverlayNative.MSG msg, nint hwnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint hwnd, uint msg, nuint wParam, nint lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool UnregisterClassW(string name, nint instance);
    [DllImport("user32.dll")] private static extern nint LoadCursorW(nint instance, nint name);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd, out OverlayNative.RECT rect);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(OverlayNative.POINT point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("gdi32.dll")] private static extern nint CreateSolidBrush(uint color);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, uint attribute, ref int value, int size);
}
