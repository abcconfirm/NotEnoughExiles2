using NotEnoughExiles2.Core.Game;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>One watched buff on the bar. EndsAtMs is null for a buff that does not run out.</summary>
public sealed record BuffChip(string Name, long? EndsAtMs, int Charges)
{
    public string Text(long nowMs) => Name +
        (EndsAtMs is { } end ? $" {Math.Max(0, (end - nowMs + 999) / 1000)}s" : " ∞") + (Charges > 1 ? $" x{Charges}" : "");
}

/// <summary>Published by the world thread. Null buffs mean the game data could not be read.</summary>
public sealed record BuffSnapshot(uint AreaHash, long AtMs, IReadOnlyList<Poe2Live.PlayerBuff>? Buffs, IReadOnlyList<BuffChip> Chips);

/// <summary>Reports watched timed buffs that ran out in a map. World thread only.</summary>
public sealed class BuffWatch
{
    public const int GoneReads = 3;          // one torn read or a quick refresh is not an expiry
    public const long SettleMs = 2000;
    private const long ReadGapMs = 2000;

    private uint _areaHash;
    private long _lastReadMs = -ReadGapMs - 1, _settledAtMs;
    private readonly Dictionary<string, (long EndsAtMs, int Missing)> _seen = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="active">In a map and alive.</param>
    /// <returns>Names of watched buffs that just ran out.</returns>
    public List<string> Update(uint areaHash, long nowMs, bool active,
        IReadOnlyList<Poe2Live.PlayerBuff>? buffs, IReadOnlyList<string> watchlist)
    {
        var expired = new List<string>();
        if (!active || areaHash != _areaHash)
        {
            _areaHash = areaHash;
            _seen.Clear();
            _settledAtMs = nowMs + SettleMs;
        }
        if (!active || buffs == null) return expired;
        if (nowMs - _lastReadMs > ReadGapMs)
        {
            _seen.Clear();
            _settledAtMs = nowMs + SettleMs;
        }
        _lastReadMs = nowMs;
        if (nowMs < _settledAtMs) return expired;

        foreach (var key in _seen.Keys)
            if (!watchlist.Contains(key, StringComparer.OrdinalIgnoreCase)) _seen.Remove(key);
        foreach (var key in watchlist)
        {
            if (Find(buffs, key) is { } buff)
            {
                // An aura or toggle does not run out, so its end is never announced.
                if (buff.TimeLeft is { } left) _seen[key] = (nowMs + (long)(left * 1000), 0);
                else _seen.Remove(key);
            }
            else if (_seen.TryGetValue(key, out var last))
            {
                // Everything vanishing at once is the area unloading, unless this buff was due anyway.
                if (buffs.Count == 0 && nowMs < last.EndsAtMs - 500) continue;
                if (last.Missing + 1 < GoneReads) { _seen[key] = last with { Missing = last.Missing + 1 }; continue; }
                _seen.Remove(key);
                expired.Add(Name(key));
            }
        }
        return expired;
    }

    public static IReadOnlyList<BuffChip> Chips(IReadOnlyList<Poe2Live.PlayerBuff>? buffs, IReadOnlyList<string> watchlist, long nowMs)
    {
        var chips = new List<BuffChip>();
        if (buffs != null)
            foreach (var key in watchlist)
                if (Find(buffs, key) is { } buff)
                    chips.Add(new BuffChip(Name(buff.Key), buff.TimeLeft is { } left ? nowMs + (long)(left * 1000) : null, buff.Charges));
        return chips;
    }

    public static string Name(string key) => key.Replace('_', ' ').Trim();

    private static Poe2Live.PlayerBuff? Find(IReadOnlyList<Poe2Live.PlayerBuff> buffs, string key)
    {
        foreach (var buff in buffs)
            if (buff.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) return buff;
        return null;
    }
}
