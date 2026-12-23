using NotEnoughExiles2.Core;
using NotEnoughExiles2.Core.Game;

namespace NotEnoughExiles2.Research;

/// <summary>Prints the local player's raw status effects and what the overlay's parser makes of them.</summary>
internal static class BuffProbe
{
    public static int Run(MemoryReader reader, nint localPlayer, nint component)
    {
        if (localPlayer == 0) { Console.Error.WriteLine("Could not resolve LocalPlayer (in game?)."); return 1; }
        if (component == 0) { Console.Error.WriteLine("Could not resolve the Buffs component."); return 1; }
        reader.TryReadStruct<nint>(component + Poe2.BuffsComponent.Owner, out var owner);
        reader.TryReadStruct<StdVector>(component + Poe2.BuffsComponent.StatusEffects, out var vector);
        var count = ((long)vector.Last - vector.First) / 8;
        Console.WriteLine($"Buffs 0x{component:X}  owner {(owner == localPlayer ? "OK" : $"MISMATCH 0x{owner:X}")}");
        Console.WriteLine($"StatusEffects @+0x{Poe2.BuffsComponent.StatusEffects:X}: 0x{vector.First:X}..0x{vector.Last:X}..0x{vector.End:X}  count={count}");

        var raw = new byte[0x60];
        for (var i = 0; i < Math.Clamp(count, 0, Poe2Live.MaxBuffs); i++)
        {
            if (!reader.TryReadStruct<nint>(vector.First + i * 8, out var effect) || reader.TryReadBytes(effect, raw) < raw.Length)
            { Console.WriteLine($"  [{i}] <unreadable>"); continue; }
            reader.TryReadStruct<nint>((nint)BitConverter.ToInt64(raw, Poe2.StatusEffect.Definition) + Poe2.StatusEffect.DefinitionKey, out var key);
            Console.WriteLine($"  [{i}] 0x{effect:X} key='{reader.ReadStringUtf16(key, 97)}' " +
                $"total={BitConverter.ToSingle(raw, Poe2.StatusEffect.TotalTime)} left={BitConverter.ToSingle(raw, Poe2.StatusEffect.TimeLeft)} " +
                $"charges={BitConverter.ToInt16(raw, Poe2.StatusEffect.Charges)}");
            for (var row = 0; row < raw.Length; row += 16)
                Console.WriteLine($"      +{row:X2}  {Convert.ToHexString(raw, row, 16)}");
        }

        var parsed = new Poe2Live(reader, 0).PlayerBuffs(localPlayer);
        Console.WriteLine(parsed == null ? "Parsed: NOT READABLE" : $"Parsed: {parsed.Count} buffs");
        foreach (var buff in parsed ?? [])
            Console.WriteLine($"  {buff.Key}  left={buff.TimeLeft?.ToString("F1") ?? "untimed"}  total={buff.TotalTime?.ToString("F1") ?? "-"}  charges={buff.Charges}");
        return parsed == null ? 1 : 0;
    }
}
