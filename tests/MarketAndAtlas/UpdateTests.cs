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

        var exe = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid():N}.exe");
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
}
