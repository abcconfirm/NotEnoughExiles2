using System.Security.Cryptography;

namespace NotEnoughExiles2.Overlay;

/// <summary>Per-run randomized display identity so no build/process/window/tray brand name is
/// visible at runtime. Build-time metadata is randomized separately by publish.ps1.</summary>
public static class RuntimeIdentity
{
    public static readonly string Name = RandomLetters(10);
    public static readonly string WindowClass = RandomLetters(12);

    private static string RandomLetters(int length)
    {
        const string alphabet = "abcdefghijklmnopqrstuvwxyz";
        Span<char> chars = stackalloc char[length];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        return new string(chars);
    }
}
