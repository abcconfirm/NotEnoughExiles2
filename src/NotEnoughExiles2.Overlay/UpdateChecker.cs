#nullable enable
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NotEnoughExiles2.Overlay;

internal static class UpdateChecker
{
    public const string ReleasesPage = "https://github.com/abcconfirm/NotEnoughExiles2/releases";
    private const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEIW6APL0Eiak5952kc8DyRiLTqOzsaKsN/338NEO03HLDrSHVfXi5UK2gwGuIxVlWzDIDa8PTPt7Ypzk+zoOegA==";
    // Clients from before the rename set this name when they start the new version.
    private const string RestartEvent = "POE2RADAR_UPDATE_READY";
    public static string Current => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
    public sealed record Result(string Current, string? Latest, bool UpdateAvailable, string Url);
    public sealed record Manifest(string Version, string Sha256, string Signature);
    private static Result? _checked;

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

    public static async Task<Result> CheckAsync()
    {
        if (_checked != null) return _checked;
        await CheckReleaseAsync(null);
        return _checked!;
    }

    // Only the single-file release build calls this, before opening the game or dashboard.
    public static bool Start(string[] args)
    {
        if (Environment.GetEnvironmentVariable(RestartEvent) is { } name)
        {
            Environment.SetEnvironmentVariable(RestartEvent, null);
            if (Guid.TryParseExact(name, "N", out _) && EventWaitHandle.TryOpenExisting(name, out var ready))
            {
                using (ready) ready.Set();
                _checked = new(Current, $"v{Current}", false, ReleasesPage);
                return false;
            }
        }
        // The last update has proven itself by now, so its backup need not clutter the user's folder.
        try { File.Delete(Environment.ProcessPath + ".previous"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Console.WriteLine("Checking for updates...");
        return CheckReleaseAsync(args).GetAwaiter().GetResult();
    }

    private static async Task<bool> CheckReleaseAsync(string[]? args)
    {
        _checked = new(Current, null, false, ReleasesPage);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3), MaxResponseContentBufferSize = 16384 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NotEnoughExiles2-UpdateCheck");
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var json = await http.GetStringAsync($"{ReleasesPage}/latest/download/update.json", timeout.Token);
            var m = JsonSerializer.Deserialize<Manifest>(json)!;
            var newer = IsNewer(m, PublicKey);
            if (!newer && m.Version != Current) return false;
            _checked = new(Current, $"v{m.Version}", newer, ReleasesPage);
            if (!newer || args == null) return false;

            using var updateLock = new FileStream(Environment.ProcessPath + ".updating", FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            Console.WriteLine($"Downloading v{m.Version}...");
            using var download = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            using var input = await http.GetStreamAsync($"{ReleasesPage}/download/v{m.Version}/NotEnoughExiles2.exe", download.Token);
            return await InstallAsync(input, m.Sha256, Environment.ProcessPath!, args, download.Token);
        }
        catch (Exception ex)
        {
            if (args != null) Console.Error.WriteLine($"Update skipped: {ex.Message}");
            return false;
        }
    }

    internal static async Task<bool> InstallAsync(Stream input, string hash, string exe, string[] args, CancellationToken token)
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
            foreach (var arg in args) start.ArgumentList.Add(arg);

            // Windows can rename the running image. Keep the old process alive until its replacement starts.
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
