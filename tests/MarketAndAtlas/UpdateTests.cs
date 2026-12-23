using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NotEnoughExiles2.Overlay;

internal static class UpdateTests
{
    internal static void VerifyRelease()
    {
        var m = JsonSerializer.Deserialize<UpdateChecker.Manifest>(File.ReadAllText("update.json"));
        if (!UpdateChecker.IsNewer(m) || m.Version != Environment.GetEnvironmentVariable("VERSION") ||
            new[] { "NotEnoughExiles2.exe", "POE2Radar.exe" }.Any(exe =>
                m.Sha256 != Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(exe)))))
            throw new InvalidDataException("Release signature, version or hash failed.");
    }

    internal static void Run()
    {
        CheckSchedule();
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "MarketAndAtlas.exe"));
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var sig = key.SignData(Encoding.UTF8.GetBytes($"2.0.0\n{hash}"), HashAlgorithmName.SHA256);
        var m = new UpdateChecker.Manifest("2.0.0", hash, Convert.ToBase64String(sig));
        if (!UpdateChecker.IsNewer(m, pub) || UpdateChecker.IsNewer(m) ||
            UpdateChecker.IsNewer(m with { Version = "2.0.1" }, pub) ||
            UpdateChecker.IsNewer(m with { Sha256 = new string('0', 64) }, pub))
            throw new InvalidDataException("Manifest verification failed.");

        var name = Guid.NewGuid().ToString("N");
        var exe = Path.Combine(AppContext.BaseDirectory, name + ".exe");
        bool Install(byte[] data, string digest) => UpdateChecker.InstallAsync(
            new MemoryStream(data), digest, exe, ["--update-child"], default).GetAwaiter().GetResult();
        try
        {
            File.WriteAllText(exe, "original");
            try { Install([1], hash); throw new Exception("Accepted damaged update"); }
            catch (InvalidDataException) { }
            try { Install([1], Convert.ToHexString(SHA256.HashData(new byte[] { 1 }))); throw new Exception("Accepted invalid exe"); }
            catch (System.ComponentModel.Win32Exception) { }
            if (File.ReadAllText(exe) != "original" || !Install(bytes, hash) ||
                File.ReadAllText(exe + ".previous") != "original")
                throw new Exception("Update rollback or restart failed");

            using var resumed = new EventWaitHandle(false, EventResetMode.ManualReset, name);
            using var parent = Process.Start(new ProcessStartInfo(exe) { ArgumentList = { "--update-parent", name } });
            if (!parent.WaitForExit(35000) || parent.ExitCode != 0 || !resumed.WaitOne(5000))
                throw new Exception("Running update failed to resume after parent exit");
        }
        finally
        {
            // The test child signals readiness just before exiting.
            for (int i = 0; ; i++)
            {
                try { File.Delete(exe); break; }
                catch (UnauthorizedAccessException) when (i < 100) { Thread.Sleep(50); }
            }
            File.Delete(exe + ".previous");
        }
    }

    // Replace only the disposable test apphost, with another copy of the test apphost.
    internal static void Restart(string name)
    {
        using var resumed = EventWaitHandle.OpenExisting(name);
        var exe = Environment.ProcessPath;
        if (!Guid.TryParseExact(name, "N", out _) || Path.GetFileName(exe) != name + ".exe")
            throw new InvalidOperationException();
        var bytes = File.ReadAllBytes(exe);
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        if (!UpdateChecker.InstallAsync(new MemoryStream(bytes), hash, exe, ["--update-child", name],
                default, running: true).GetAwaiter().GetResult() || resumed.WaitOne(250))
            throw new Exception("Updated child continued before the parent exited");
    }

    private static void CheckSchedule()
    {
        const long start = 1234, interval = 1_800_000;
        var restarted = new UpdateState(true, start);
        if (restarted.Status.UpdateAvailable || restarted.DelayMs(start) != interval)
            throw new Exception("A restarted child must not repeat the startup check");
        var first = new UpdateChecker.Manifest("2.0.0", "", "");
        var updates = new UpdateState(true);
        if (!updates.BeginCheck(start) || updates.BeginCheck(start + interval))
            throw new Exception("Checks must start immediately and never overlap");
        updates.FinishCheck(first);
        if (updates.Status is not { Latest: "v2.0.0", CanInstall: true, Dismissed: false } ||
            updates.DelayMs(start) != interval || updates.BeginCheck(start + interval - 1) ||
            !updates.BeginCheck(start + interval) || updates.BeginInstall("v2.0.0"))
            throw new Exception("Check exactly every 30 minutes and exclude installs during checks");
        updates.FinishCheck(null);
        if (updates.Available != first || !updates.Status.CanInstall)
            throw new Exception("Offline checks must preserve the signed update");
        updates.Dismiss("v2.0.0");
        if (!updates.BeginCheck(start + 2 * interval)) throw new Exception("Later stopped polling");
        updates.FinishCheck(first);
        if (!updates.Status.Dismissed || !updates.BeginCheck(start + 3 * interval))
            throw new Exception("Later must suppress the same version");
        updates.FinishCheck(first with { Version = "2.0.1" });
        updates.Dismiss("v2.0.0");
        if (updates.Status.Dismissed || updates.BeginInstall("v2.0.0") || !updates.BeginInstall("v2.0.1") ||
            updates.BeginInstall("v2.0.1") || updates.BeginCheck(start + 4 * interval) || !updates.Status.Installing)
            throw new Exception("A new version must reappear and only accept one matching install");
        updates.InstallFailed();
        if (!updates.Status.Failed || !updates.BeginInstall("v2.0.1") || updates.Status.Failed)
            throw new Exception("Failed installations must allow retry");

        var dev = new UpdateState(false);
        dev.BeginCheck(start);
        dev.FinishCheck(first);
        if (!dev.Status.UpdateAvailable || dev.Status.CanInstall || dev.BeginInstall("v2.0.0"))
            throw new Exception("Development builds only notify");
    }
}
