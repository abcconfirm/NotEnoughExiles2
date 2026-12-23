using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Pricing;

namespace NotEnoughExiles2.Overlay.Items;

/// <summary>Totals every stash tab seen in one area, recognised by shared item addresses. No game access.</summary>
public sealed class StashTotal
{
    public const int MaxTabs = 200;
    public const int MaxItems = 20000;

    private readonly record struct Entry(double Exalted, int Tab);
    private readonly Dictionary<nint, Entry> _items = new();
    private readonly Dictionary<int, HashSet<nint>> _tabAddrs = new();
    private int _tabCount;
    private double _exalted;
    private nint _area;
    private long _revision = long.MinValue;
    private string _league = "";

    public int Tabs => _tabCount;
    public double Exalted => _exalted;

    public void Reset()
    {
        Clear();
        _area = 0;
        _revision = long.MinValue;
        _league = "";
    }

    public void Update(Poe2Live.ItemPanelScan scan, Func<Poe2Live.ItemDetails, PriceResult?> price, nint area,
        long priceRevision, string? league)
    {
        if (area != _area)
        {
            Clear();
            _area = area;
        }
        if (priceRevision != _revision)
        {
            if (_revision != long.MinValue)
            {
                var sameLeague = !string.IsNullOrWhiteSpace(league) && !string.IsNullOrWhiteSpace(_league) &&
                    string.Equals(league.Trim(), _league.Trim(), StringComparison.OrdinalIgnoreCase);
                if (!sameLeague) Clear();
            }
            _revision = priceRevision;
            _league = league?.Trim() ?? "";
        }
        if (!scan.Complete) return;

        var current = new Dictionary<nint, double>();
        foreach (var slot in scan.Slots)
        {
            if (slot.Panel != UiItemPanelKind.Stash || !slot.InViewport) continue;
            var addr = slot.Item.ItemAddr;
            if (addr == 0 || current.ContainsKey(addr)) continue;
            current[addr] = ValueOf(slot.Item, price);
        }
        if (current.Count == 0) return;

        int target = 0, bestHits = 0;
        var hits = new Dictionary<int, int>();
        foreach (var addr in current.Keys)
            if (_items.TryGetValue(addr, out var old))
            {
                hits.TryGetValue(old.Tab, out var count);
                hits[old.Tab] = count + 1;
            }
        foreach (var (tab, count) in hits)
            if (count > bestHits || (count == bestHits && tab < target))
            {
                bestHits = count;
                target = tab;
            }

        var isNew = target == 0;
        if (isNew)
        {
            if (_tabCount >= MaxTabs || _items.Count >= MaxItems) return;
            target = _tabCount + 1;
        }

        if (_tabAddrs.Remove(target, out var oldAddrs))
            foreach (var addr in oldAddrs)
                if (_items.TryGetValue(addr, out var old) && old.Tab == target)
                {
                    _items.Remove(addr);
                    _exalted -= old.Exalted;
                }
        if (isNew) _tabCount++;
        if (!_tabAddrs.TryGetValue(target, out var tabAddrs))
            _tabAddrs[target] = tabAddrs = new HashSet<nint>();

        foreach (var (addr, value) in current)
        {
            if (_items.TryGetValue(addr, out var old))
            {
                _exalted -= old.Exalted;
                if (_tabAddrs.TryGetValue(old.Tab, out var oldSet)) oldSet.Remove(addr);
            }
            else if (_items.Count >= MaxItems) continue;
            _items[addr] = new(value, target);
            _exalted += value;
            tabAddrs.Add(addr);
        }
    }

    private void Clear()
    {
        _items.Clear();
        _tabAddrs.Clear();
        _tabCount = 0;
        _exalted = 0;
    }

    private static double ValueOf(Poe2Live.ItemDetails item, Func<Poe2Live.ItemDetails, PriceResult?> price)
    {
        if (price(item) is not { } entry || !double.IsFinite(entry.Exalted) || entry.Exalted <= 0) return 0;
        var total = entry.Exalted * Math.Max(1, item.Stack);
        return double.IsFinite(total) && total > 0 ? total : 0;
    }
}
