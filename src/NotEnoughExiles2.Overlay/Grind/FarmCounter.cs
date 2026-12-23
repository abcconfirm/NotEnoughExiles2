using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Pricing;

namespace NotEnoughExiles2.Overlay.Grind;

public readonly record struct GrindKills(int Normal, int Magic, int Rare, int Unique)
{
    public int Total => Normal + Magic + Rare + Unique;
}

public readonly record struct FarmTotals(double CollectedEx, long Unpriced, GrindKills Kills, bool Sampled);

internal sealed class FarmCounter
{
    // Match ResolveGrindPrice. Addresses, stack layout and identification can all change in place.
    private readonly record struct Key(string Name, string? UniqueArt);
    private readonly Dictionary<Key, long> _net = new();
    private Dictionary<Key, long>? _accepted, _previous;
    private readonly Dictionary<uint, Poe2Live.Rarity> _monsters = new();
    private readonly int[] _kills = new int[4];
    private double _ex;
    private long _unpriced;
    private bool _sampled;

    public FarmTotals Totals => new(_ex, _unpriced, new(_kills[0], _kills[1], _kills[2], _kills[3]), _sampled);
    public bool BagReady { get; private set; }

    public void EndVisit()
    {
        _accepted = _previous = null;
        BagReady = false;
    }

    public void Observe(List<Poe2Live.EntityDot> entities)
    {
        foreach (var e in entities)
        {
            if (e.Category != Poe2Live.EntityCategory.Monster || e.IsFriendly || !e.HasLife || e.HpCur < 0) continue;
            if (!_monsters.TryGetValue(e.Id, out var rarity))
            {
                if (!e.IsAlive || e.Rarity is < Poe2Live.Rarity.Normal or > Poe2Live.Rarity.Unique ||
                    string.IsNullOrEmpty(e.Metadata) || JunkFilter.IsJunk(e.Metadata) ||
                    e.Metadata.Contains("Daemon", StringComparison.OrdinalIgnoreCase) ||
                    e.Metadata.Contains("Invisible", StringComparison.OrdinalIgnoreCase) ||
                    e.Metadata.Contains("Summoned", StringComparison.OrdinalIgnoreCase)) continue;
                _monsters.Add(e.Id, e.Rarity);
            }
            else if (!e.IsAlive && rarity != Poe2Live.Rarity.NonMonster)
            {
                _kills[(int)rarity]++;
                _monsters[e.Id] = Poe2Live.Rarity.NonMonster; // Already counted, including later phases.
            }
        }
    }

    public void Sample(IReadOnlyList<Poe2Live.ItemDetails>? items, Func<GroundItemObservation, PriceResult?> price)
    {
        BagReady = false;
        var previous = _previous;
        _previous = null;
        if (items == null) return;
        var current = new Dictionary<Key, long>();
        foreach (var item in items)
        {
            var art = item.Rarity == Poe2Live.Rarity.Unique ? item.Art : null;
            if (string.IsNullOrWhiteSpace(item.BaseName) || item.Stack is < 1 or > 1_000_000 ||
                (item.Rarity == Poe2Live.Rarity.Unique && string.IsNullOrWhiteSpace(art))) return;
            var key = new Key(item.BaseName, art);
            current[key] = current.GetValueOrDefault(key) + item.Stack;
        }
        BagReady = _sampled = true;
        if (_accepted == null)
        {
            _accepted = current;
            return;
        }
        _previous = current;
        if (previous == null) return;
        // Confirm independently: another pickup must not delay a stable change to this item.
        var changed = false;
        foreach (var key in current.Keys.Union(_accepted.Keys).ToArray())
        {
            var count = current.GetValueOrDefault(key);
            var delta = count - _accepted.GetValueOrDefault(key);
            if (delta == 0 || count != previous.GetValueOrDefault(key)) continue;
            if (count == 0) _accepted.Remove(key);
            else _accepted[key] = count;
            var net = _net.GetValueOrDefault(key) + delta;
            if (net == 0) _net.Remove(key);
            else _net[key] = net;
            changed = true;
        }
        if (changed) Reprice(price);
    }

    public long Currency(string name)
    {
        foreach (var (key, count) in _net)
            if (key.UniqueArt == null && key.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return count;
        return 0;
    }

    public void Reprice(Func<GroundItemObservation, PriceResult?> price)
    {
        _ex = 0;
        _unpriced = 0;
        foreach (var (key, count) in _net)
        {
            PriceResult? quote;
            try
            {
                quote = price(new(0, key.Name, key.UniqueArt, true,
                    key.UniqueArt == null ? Poe2Live.Rarity.NonMonster : Poe2Live.Rarity.Unique));
            }
            catch { quote = null; }
            if (quote is { Exalted: > 0 } q && double.IsFinite(_ex + q.Exalted * count)) _ex += q.Exalted * count;
            else _unpriced += Math.Abs(count);
        }
    }
}
