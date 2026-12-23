using NotEnoughExiles2.Core;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Config;
using System.Runtime.InteropServices;

Console.SetOut(ConsoleLog.Session.Output);
Console.SetError(ConsoleLog.Session.Error);
AppDomain.CurrentDomain.UnhandledException += (_, e) => RecordFailure(e.ExceptionObject);

Console.WriteLine($"{RuntimeIdentity.Name} — map/radar overlay");
Console.WriteLine("=============================");
#if AUTO_UPDATE
if (UpdateChecker.Start(args)) return 0;
#endif
NotEnoughExiles2.Overlay.Gui.SplashScreen.Show(RadarSettings.Load().HideFromCapture);

var pidIndex = Array.IndexOf(args, "--pid");
var pid = 0;
if (pidIndex >= 0 && (pidIndex + 1 == args.Length || !int.TryParse(args[pidIndex + 1], out pid) || pid <= 0))
    return Fail("--pid requires a positive numeric game process ID.", 1);

using var process = pidIndex < 0 ? ProcessHandle.AttachToPoE() : ProcessHandle.AttachToProcess(pid);
if (process is null)
    return Fail("Path of Exile 2 is not running. Start the game and try again.", 1);

Console.WriteLine($"Attached to {process.ProcessName} (PID {process.ProcessId})");

var reader = new MemoryReader(process);
var slot = Bootstrap.ResolveGameStateSlot(process, reader);
if (slot == 0)
    return Fail("Could not resolve GameState. Load into a zone and try again.", 2);

Console.WriteLine();
Console.WriteLine("Radar running. Open the in-game map to see terrain + entities.");
Console.WriteLine("Atlas: open it in-game; rings are auto-positioned.");
Console.WriteLine("Use the tray menu to exit. Hotkeys are listed below.");

using var app = new RadarApp(process, reader, slot, args);
try
{
    Program.LogLifecycle("running");
    app.Run();
    Program.LogLifecycle(app.ExitReason);
}
catch (Exception ex)
{
    return RecordFailure(ex);
}

Console.WriteLine("Done.");
return 0;

static int Fail(string message, int code)
{
    Console.Error.WriteLine(message);
    Program.MessageBoxW(0, message, RuntimeIdentity.Name, 0x10); // MB_ICONERROR
    return code;
}

static int RecordFailure(object error)
{
    Program.LogLifecycle($"exception {error.GetType().Name}");
    var message = "The overlay stopped unexpectedly.";
    try
    {
        var crashLog = Path.Combine(DataFolder.Root, "crash.log");
        File.WriteAllText(crashLog,
            $"{DateTime.Now:O}\n{error}\n");
        message += $" Check {crashLog} for details.";
    }
    catch { /* best-effort diagnostics */ }
    Console.Error.WriteLine(error);
    return Fail(message, 1);
}

partial class Program
{
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int MessageBoxW(nint owner, string message, string title, uint flags);

    internal static void LogLifecycle(string reason)
    {
        try
        {
            File.AppendAllText(Path.Combine(DataFolder.Root, "session.log"),
                $"{DateTimeOffset.Now:O} {Environment.ProcessId} {reason}\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
