#nullable enable
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NotEnoughExiles2.Overlay;

internal sealed class UpdateChecker : IDisposable
{
    public const string ReleasesPage = "https://github.com/abcconfirm/NotEnoughExiles2/releases";
    private const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEIW6APL0Eiak5952kc8DyRiLTqOzsaKsN/338NEO03HLDrSHVfXi5UK2gwGuIxVlWzDIDa8PTPt7Ypzk+zoOegA==";
    // Clients from before the rename set this name when they start the new version.
    private const string RestartEvent = "POE2RADAR_UPDATE_READY";
    public static string Current => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
    public sealed record Manifest(string Version, string Sha256, string Signature);
    private const string ParentPid = "NEE2_UPDATE_PARENT";
    private static UpdateState? _startup = null;
    private readonly UpdateState _state = _startup ?? new(false);
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _install = new(0, 1);
    private readonly Task _worker;
    private bool _disposed;

    public UpdateChecker(string[] args, Action restart)
    {
        _worker = Task.Run(() => MonitorAsync(args, restart, _stop.Token));
    }

    public UpdateStatus Status => _state.Status;

    public void Dismiss(string latest)
    {
        lock (_state) _state.Dismiss(latest);
    }

    public bool RequestInstall(string latest)
    {
        lock (_state)
        {
            if (_disposed || !_state.BeginInstall(latest)) return false;
            _install.Release();
            return true;
        }
    }

    private async Task MonitorAsync(string[] args, Action restart, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (await _install.WaitAsync((int)_state.DelayMs(Environment.TickCount64), token))
                {
                    if (await DownloadAsync(_state.Available!, args, true, token))
                    {
                        restart();
                        return;
                    }
                    lock (_state) _state.InstallFailed();
                    continue;
                }

                lock (_state)
                    if (!_state.BeginCheck(Environment.TickCount64)) continue;
                var manifest = await CheckAsync(token);
                lock (_state) _state.FinishCheck(manifest);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    public void Dispose()
    {
        lock (_state) _disposed = true;
        _stop.Cancel();
        _worker.GetAwaiter().GetResult();
        _install.Dispose();
        _stop.Dispose();
    }

    internal static bool IsNewer(Manifest m, string key = PublicKey)
    {
        if (!Version.TryParse(m.Version, out var version) || version.Build < 0 ||
            version.Revision >= 0 || version.ToString() != m.Version || version <= Version.Parse(Current) ||
            m.Sha256.Length != 64 || !m.Sha256.All(Uri.IsHexDigit)) return false;

        using var verifier = ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
        return verifier.VerifyData(Encoding.UTF8.GetBytes($"{m.Version}\n{m.Sha256}"),
            Convert.FromBase64String(m.Signature), HashAlgorithmName.SHA256);
    }

    // Only the single-file release build calls this, before opening the game or dashboard.
    public static bool Start(string[] args)
    {
        if (Environment.GetEnvironmentVariable(RestartEvent) is { } name)
        {
            Environment.SetEnvironmentVariable(RestartEvent, null);
            var parent = Environment.GetEnvironmentVariable(ParentPid);
            Environment.SetEnvironmentVariable(ParentPid, null);
            if (Guid.TryParseExact(name, "N", out _) && EventWaitHandle.TryOpenExisting(name, out var ready))
            {
                using (ready)
                using (var previous = int.TryParse(parent, out int pid) && pid != Environment.ProcessId
                    ? Process.GetProcessById(pid) : null)
                {
                    // Pin the process before signaling, so its PID cannot be reused under us.
                    _ = previous?.SafeHandle;
                    ready.Set();
                    // Wait for final settings writes, WebView2 shutdown and even a pinned API port. A hung parent must not block us forever.
                    previous?.WaitForExit(30000);
                }
#if AUTO_UPDATE
                _startup = new(true, restartedAt: Environment.TickCount64);
#endif
                return false;
            }
        }
#if AUTO_UPDATE
        // The last update has proven itself by now, so its backup need not clutter the user's folder.
        try { File.Delete(Environment.ProcessPath + ".previous"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Console.WriteLine("Checking for updates...");
        _startup = new(true);
        _startup.BeginCheck(Environment.TickCount64);
        _startup.FinishCheck(CheckAsync(default).GetAwaiter().GetResult());
        return _startup.Available is { } newer && DownloadAsync(newer, args, false, default).GetAwaiter().GetResult();
#else
        return false;
#endif
    }

    private static HttpClient Client()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3), MaxResponseContentBufferSize = 16384 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NotEnoughExiles2-UpdateCheck");
        return http;
    }

    private static async Task<Manifest?> CheckAsync(CancellationToken token)
    {
        try
        {
            using var http = Client();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var json = await http.GetStringAsync($"{ReleasesPage}/latest/download/update.json", timeout.Token);
            var m = JsonSerializer.Deserialize<Manifest>(json)!;
            return IsNewer(m) || m.Version == Current ? m : null;
        }
        catch (Exception) { return null; }
    }

    private static async Task<bool> DownloadAsync(Manifest m, string[] args, bool running, CancellationToken token)
    {
        try
        {
            if (!IsNewer(m)) return false;
            using var http = Client();
            using var updateLock = new FileStream(Environment.ProcessPath + ".updating", FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            Console.WriteLine($"Downloading v{m.Version}...");
            using var download = CancellationTokenSource.CreateLinkedTokenSource(token);
            download.CancelAfter(TimeSpan.FromMinutes(3));
            using var input = await http.GetStreamAsync($"{ReleasesPage}/download/v{m.Version}/NotEnoughExiles2.exe", download.Token);
            return await InstallAsync(input, m.Sha256, Environment.ProcessPath!, args, download.Token, running);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Update skipped: {ex.Message}");
            return false;
        }
    }

    internal static async Task<bool> InstallAsync(Stream input, string hash, string exe, string[] args, CancellationToken token, bool running = false)
    {
        var staged = $"{exe}.{Guid.NewGuid():N}.tmp";
        var backup = exe + ".previous";
        try
        {
            await using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                await input.CopyToAsync(file, token);
                file.Position = 0;
                if (Convert.ToHexString(await SHA256.HashDataAsync(file, token)) != hash)
                    throw new InvalidDataException("Update checksum mismatch.");
            }

            var name = Guid.NewGuid().ToString("N");
            using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, name);
            var start = new ProcessStartInfo(exe) { UseShellExecute = false };
            start.Environment[RestartEvent] = name;
            start.Environment[ParentPid] = running ? Environment.ProcessId.ToString() : null;
            foreach (var arg in args) start.ArgumentList.Add(arg);

            // Windows can rename the running image. Keep the old process alive until its replacement starts.
            token.ThrowIfCancellationRequested();
            File.Replace(staged, exe, backup);
            try
            {
                using var child = Process.Start(start)!;
                for (int i = 0; i < 300; i++)
                {
                    if (ready.WaitOne(100)) return true;
                    if (child.HasExited)
                    {
                        if (ready.WaitOne(0)) return true;
                        throw new IOException("Updated application exited during startup.");
                    }
                }
                if (!child.HasExited && string.Equals(child.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase))
                {
                    child.Kill();
                    child.WaitForExit();
                }
                throw new TimeoutException("Updated application did not start.");
            }
            catch
            {
                File.Replace(backup, exe, null);
                throw;
            }
        }
        finally { File.Delete(staged); }
    }
}
