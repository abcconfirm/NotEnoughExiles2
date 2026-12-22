using POE2Radar.Core;
using POE2Radar.Overlay;
using System.Runtime.InteropServices;

ConsoleQuickEdit.Disable();
try { Console.Title = RuntimeIdentity.Name; } catch { /* no console attached */ }
Console.WriteLine($"{RuntimeIdentity.Name} — map/radar overlay");
Console.WriteLine("=============================");

AppDomain.CurrentDomain.UnhandledException += (_, e) => RecordFailure(e.ExceptionObject);

static void LogLifecycle(string reason)
{
    try
    {
        File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "session.log"),
            $"{DateTimeOffset.Now:O} {Environment.ProcessId} {reason}\n");
    }
    catch (IOException) { }
    catch (UnauthorizedAccessException) { }
}

static void RecordFailure(object error)
{
    // A closed console pipe must not prevent the crash report from reaching disk.
    LogLifecycle($"exception {error.GetType().Name}");
    try
    {
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"),
            $"{DateTime.Now:O}\n{error}\n");
    }
    catch { /* best-effort diagnostics */ }
    try { Console.Error.WriteLine(error); } catch (IOException) { }
}
#if AUTO_UPDATE
if (UpdateChecker.Start(args)) return 0;
#endif

var pidIndex = Array.IndexOf(args, "--pid");
if (pidIndex >= 0 && (pidIndex + 1 == args.Length || !int.TryParse(args[pidIndex + 1], out _)))
{
    Console.Error.WriteLine("--pid requires a numeric game process ID.");
    return 1;
}

using var process = pidIndex < 0 ? ProcessHandle.AttachToPoE() : ProcessHandle.AttachToProcess(int.Parse(args[pidIndex + 1]));
if (process is null)
{
    Console.Error.WriteLine("PoE2 not running (no matching process found).");
    return 1;
}
Console.WriteLine($"Attached to {process.ProcessName} (PID {process.ProcessId})");

var reader = new MemoryReader(process);

var slot = Bootstrap.ResolveGameStateSlot(process, reader);
if (slot == 0)
    return 2;

Console.WriteLine();
Console.WriteLine("Radar running. Open the in-game map to see terrain + entities.");
Console.WriteLine("Atlas: open it in-game; rings are auto-positioned. F10 over a tile = inspect its map/content/biome.");
Console.WriteLine("Ctrl+C to exit.");

using var app = new RadarApp(process, reader, slot);
// Windows ends the process right after these, so without a line here it looks like a crash.
using var consoleClosed = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => LogLifecycle("console window closed"));
using var signedOut = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => LogLifecycle("Windows shutdown"));
Console.CancelKeyPress += (_, e) => { e.Cancel = true; app.RequestShutdown(); };
try
{
    LogLifecycle("running");
    app.Run();
    LogLifecycle(app.ExitReason);
}
catch (Exception ex)
{
    RecordFailure(ex);
    return 1;
}

Console.WriteLine("Done.");
return 0;

// Console selections can block Console.WriteLine and stall the overlay's worker threads.
// This only changes the overlay's own console input mode.
static partial class ConsoleQuickEdit
{
    private const int StdInputHandle = -10;
    private const uint QuickEdit = 0x0040;
    private const uint ExtendedFlags = 0x0080;

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleMode(nint handle, out uint mode);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConsoleMode(nint handle, uint mode);

    public static void Disable()
    {
        var handle = GetStdHandle(StdInputHandle);
        if (handle != 0 && handle != -1 && GetConsoleMode(handle, out var mode) && (mode & QuickEdit) != 0)
            SetConsoleMode(handle, (mode & ~QuickEdit) | ExtendedFlags);
    }
}
