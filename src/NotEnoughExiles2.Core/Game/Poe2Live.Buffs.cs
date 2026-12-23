namespace NotEnoughExiles2.Core.Game;

public sealed partial class Poe2Live
{
    /// <summary>One active buff or debuff. A null time means it does not run out (auras, toggles).</summary>
    public readonly record struct PlayerBuff(string Key, float? TimeLeft, float? TotalTime, int Charges);

    public const int MaxBuffs = 256;
    private const float MaxBuffSeconds = 86400f;

    private nint _plBuffs, _plBuffsFor;
    private readonly Dictionary<nint, string> _buffKeys = new();   // BuffDefinitions row → key
    private readonly byte[] _buffRow = new byte[Poe2.StatusEffect.ReadSize];

    /// <summary>Active buffs of the local player, or null when they cannot be read plausibly.</summary>
    public IReadOnlyList<PlayerBuff>? PlayerBuffs(nint localPlayer)
    {
        if (localPlayer != _plBuffsFor) { _plBuffsFor = localPlayer; _plBuffs = 0; _buffKeys.Clear(); }
        if (localPlayer == 0) return null;
        if (_plBuffs == 0) _plBuffs = ResolveComponent(localPlayer, "Buffs");
        if (_plBuffs == 0) return null;
        if (Ptr(_plBuffs + Poe2.BuffsComponent.Owner) != localPlayer) { _plBuffs = 0; return null; }
        if (!_reader.TryReadStruct<StdVector>(_plBuffs + Poe2.BuffsComponent.StatusEffects, out var vector)) return null;
        if (vector.First == 0 && vector.Last == 0 && vector.End == 0) return [];
        var bytes = (long)vector.Last - vector.First;
        if (vector.First < 0x10000 || vector.End >= 0x7FFFFFFFFFFF || vector.Last > vector.End ||
            bytes < 0 || bytes % 8 != 0 || bytes > MaxBuffs * 8) return null;

        var result = new List<PlayerBuff>();
        var bad = 0;
        for (var offset = 0; offset < bytes; offset += 8)
        {
            var effect = Ptr(vector.First + offset);
            if (effect == 0 || _reader.TryReadBytes(effect, _buffRow) < _buffRow.Length) { bad++; continue; }
            var definition = (nint)BitConverter.ToInt64(_buffRow, Poe2.StatusEffect.Definition);
            if (definition == 0) continue;
            if (!TryBuffTimes(BitConverter.ToSingle(_buffRow, Poe2.StatusEffect.TotalTime),
                    BitConverter.ToSingle(_buffRow, Poe2.StatusEffect.TimeLeft), out var total, out var left) ||
                BuffKey(definition) is not { } key) { bad++; continue; }
            AddBuff(result, new PlayerBuff(key, left, total,
                Math.Max(0, (int)BitConverter.ToInt16(_buffRow, Poe2.StatusEffect.Charges))));
        }
        // An effect can be freed mid-read. Mostly bad rows mean the offsets are wrong.
        return bad > result.Count || (bytes > 0 && result.Count == 0) ? null : result;
    }

    /// <summary>False for values no real buff has. Untimed buffs come back with null times.</summary>
    public static bool TryBuffTimes(float rawTotal, float rawLeft, out float? total, out float? left)
    {
        total = left = null;
        if (float.IsPositiveInfinity(rawTotal) || float.IsPositiveInfinity(rawLeft)) return !float.IsNaN(rawTotal) && !float.IsNaN(rawLeft);
        if (!(rawTotal is >= 0 and <= MaxBuffSeconds && rawLeft is >= -1 and <= MaxBuffSeconds)) return false;
        if (rawTotal == 0 && rawLeft <= 0) return true;
        total = rawTotal;
        left = Math.Max(0, rawLeft);
        return true;
    }

    public static bool IsBuffKey(string? key) => key is { Length: >= 2 and <= 96 } &&
        key.All(c => c is >= ' ' and <= '~') && key.Any(char.IsAsciiLetter);

    private string? BuffKey(nint definition)
    {
        if (_buffKeys.TryGetValue(definition, out var known)) return known;
        var key = _reader.ReadStringUtf16(Ptr(definition + Poe2.StatusEffect.DefinitionKey), 97).Trim();
        if (!IsBuffKey(key)) return null;
        if (_buffKeys.Count >= 1024) _buffKeys.Clear();
        return _buffKeys[definition] = key;
    }

    /// <summary>Several copies of one buff show as one entry with the copies counted as stacks.</summary>
    private static void AddBuff(List<PlayerBuff> buffs, PlayerBuff buff)
    {
        var i = buffs.FindIndex(b => b.Key == buff.Key);
        if (i < 0) { buffs.Add(buff); return; }
        var longest = buffs[i].TimeLeft is null || buff.TimeLeft <= buffs[i].TimeLeft ? buffs[i] : buff;
        buffs[i] = longest with { Charges = Math.Max(1, buffs[i].Charges) + Math.Max(1, buff.Charges) };
    }
}
