using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Pricing;

namespace NotEnoughExiles2.Overlay.Grind;

public enum GrindAreaKind { Map, TownHideout, Other }

/// <summary>A ground item observed on the world walk. <see cref="Id"/> is the entity id.</summary>
public sealed record GroundItemObservation(uint Id, string? Name, string? Art, bool Identified,
    Poe2Live.Rarity Rarity, int Stack = 1);

public sealed record GrindDropSummary(string Name, int Stack, double Exalted, bool Thin);

/// <summary>
/// One unique map (area hash) visited this session. There is no verified map-completion signal, so
/// leaving a map only marks it left: <see cref="State"/> is active / left / resumed (returned after
/// leaving). <see cref="Resumed"/> and <see cref="Visits"/> retain the revisit detail while active.
/// </summary>
public sealed record GrindMapRow(uint Hash, string Name, string Code, int Level, long DurationMs,
    int ItemCount, double ValueExalted, bool Active, bool Resumed, int Visits,
    IReadOnlyList<GrindDropSummary> TopDrops)
{
    public string State => MapGrindTracker.DescribeState(Active, Resumed);
}

public sealed record GrindSnapshot(
    long OverallMs, long MapMs, long TownHideoutMs, long OtherMs, int VisitedMaps,
    GrindMapRow? ActiveMap, IReadOnlyList<GrindMapRow> Maps, double TotalLootExalted,
    double ExPerHourMap, double ExPerHourOverall,
    GrindMapRow? LastMap, GrindMapRow? BestMap, IReadOnlyList<GrindDropSummary> TopDrops);

/// <summary>Cheap lock-protected live totals for the in-game HUD (no sorting or top-drop walks).</summary>
public readonly record struct GrindLiveSummary(
    bool HasActiveMap, string MapName, string MapCode, long ActiveMapDurationMs,
    double ActiveMapValueExalted, double SessionValueExalted,
    long MapMs, long OverallMs, double ExPerHourMap, double ExPerHourOverall);

/// <summary>Immutable preformatted HUD snapshot published by the world thread for the render thread.</summary>
public sealed record GrindHudSnapshot(bool HasActiveMap, string Title, string TimeText,
    string ValueSeenText, string SessionRateText, uint ValueColor = 0, uint RateColor = 0);

/// <summary>
/// In-memory map/session grind stats. Time is accumulated per area hash; only endgame Map* codes
/// are map rows, while towns/hideouts are excluded from map rows and counted separately. Loot is
/// priced ground loot seen (distinct priced entities by id), never collected items, sales or profit.
/// Leaving a map marks it left rather than completed; returning resumes the same row. All public
/// members are thread-safe for the API/dashboard readers and reset.
/// </summary>
public sealed class MapGrindTracker
{
    private const int MapTopDrops = 3;
    private const int SessionTopDrops = 5;

    /// <summary>User-facing label for priced ground loot seen totals (never collected/profit).</summary>
    public const string GroundLootSeenLabel = "Priced ground loot seen";

    private sealed class DropEntry
    {
        public uint Id;
        public string BaseName = "";
        public string? Art;
        public bool Identified = true;
        public Poe2Live.Rarity Rarity = Poe2Live.Rarity.NonMonster;
        public int Stack = 1;
        public string Name = "";
        public string Group = "Other";
        public double UnitEx;
        public double TotalEx;
        public bool Priced;
        public bool Thin;
    }

    private sealed class MapRun
    {
        public uint Hash;
        public string Code = "";
        public string Name = "";
        public int Level;
        public long DurationMs;
        public int Visits;
        public int PricedCount;
        public double PricedTotalEx;
        public readonly Dictionary<uint, DropEntry> Drops = new();
    }

    private readonly object _gate = new();
    private readonly Dictionary<uint, MapRun> _maps = new();
    private readonly List<uint> _mapOrder = new();
    private readonly List<uint> _leftOrder = new();
    private uint _activeHash;
    private GrindAreaKind _activeKind;
    private bool _hasActive;
    private long _lastMs;
    private bool _hasTick;
    private bool _paused = true;
    private long _overallMs;
    private long _townHideoutMs;
    private long _otherMs;
    private long _seenPriceRevision = long.MinValue;
    private double _seenUniqueFloor = -1;
    private double _seenCurrencyFloor = -1;
    private double _seenOtherFloor = -1;
    private int _seenMinQuantity = int.MinValue;

    /// <summary>
    /// Repo world-area evidence: endgame maps use the <c>Map*</c> code prefix. Towns carry the
    /// ZoneGuide <c>Town</c> flag (plus the <c>*_town</c>/CurrentTown codes), and hideouts use
    /// <c>Hideout*</c>, <c>PersonalHideout</c>, <c>GuildHideout*</c> or the claimable
    /// <c>MapHideout*_Claimable</c> codes. Campaign zones (<c>G1_*</c> etc.) and logbooks are
    /// neither maps nor town/hideout.
    /// </summary>
    public static GrindAreaKind ClassifyArea(string? areaCode, string? areaName = null)
    {
        var code = (areaCode ?? "").Trim();
        var zone = ZoneGuide.Shared.Area(code);
        var name = (areaName ?? zone?.Name ?? "").Trim();
        static bool Has(string value, string term) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
        if (zone is { Town: true } || Has(code, "Hideout") || Has(name, "Hideout") ||
            code.Equals("CurrentTown", StringComparison.OrdinalIgnoreCase) ||
            code.EndsWith("_town", StringComparison.OrdinalIgnoreCase) || Has(name, "Town"))
            return GrindAreaKind.TownHideout;
        if (code.StartsWith("Map", StringComparison.OrdinalIgnoreCase))
            return GrindAreaKind.Map;
        return GrindAreaKind.Other;
    }

    /// <summary>Same category buckets as the existing ground-loot value overlay.</summary>
    public static string CategoryGroup(string? category)
    {
        var value = category ?? "";
        if (value.StartsWith("Unique", StringComparison.OrdinalIgnoreCase)) return "Uniques";
        return value switch
        {
            "PrecursorTablets" => "Tablets",
            "Currency" => "Currency",
            "Forgemarks" => "Forgemarks",
            "Runes" => "Runes",
            "SoulCores" => "SoulCores",
            "Essences" => "Essences",
            "Fragments" => "Fragments",
            "UncutGems" => "UncutGems",
            "Delirium" => "Delirium",
            "Breach" => "Breach",
            "Ritual" => "Ritual",
            "Abyss" => "Abyss",
            "Expedition" => "Expedition",
            "Verisium" => "Verisium",
            "Idols" => "Idols",
            "LineageSupportGems" => "Gems",
            _ => "Other",
        };
    }

    /// <summary>Map row state label: active (currently here) / left (not returned) / resumed (returned).</summary>
    public static string DescribeState(bool active, bool resumed) =>
        active ? "active" : resumed ? "resumed" : "left";

    /// <summary>
    /// World-thread update. <paramref name="nowMs"/> is a monotonic millisecond clock (e.g.
    /// Environment.TickCount64). <paramref name="price"/> resolves the same ground item identity the
    /// ground overlay uses; <paramref name="floor"/> is the existing per-group Exalted floor.
    /// <paramref name="priceRevision"/> is the PriceBook revision: entries are only re-quoted when
    /// new/changed, when the revision changes, or when a floor/quantity setting changes.
    /// </summary>
    public void Update(uint areaHash, string areaCode, string? areaName, int areaLevel,
        IReadOnlyList<GroundItemObservation>? items, long nowMs, bool enabled,
        Func<GroundItemObservation, PriceResult?> price, Func<string, double> floor, int minQuantity = 0,
        long priceRevision = 0)
    {
        lock (_gate)
        {
            if (!enabled)
            {
                if (_hasTick && !_paused) AddElapsedLocked(Math.Max(0, nowMs - _lastMs));
                _paused = true;
                _hasTick = true;
                _lastMs = nowMs;
                return;
            }

            if (!_hasTick || _paused)
            {
                _paused = false;
                _hasTick = true;
                _lastMs = nowMs;
            }
            else
            {
                var delta = Math.Max(0, nowMs - _lastMs);
                _lastMs = nowMs;
                AddElapsedLocked(delta);
            }

            var kind = ClassifyArea(areaCode, areaName);
            if (!_hasActive || areaHash != _activeHash)
            {
                if (_hasActive && _activeKind == GrindAreaKind.Map) MarkLeftLocked(_activeHash);
                _activeHash = areaHash;
                _activeKind = kind;
                _hasActive = true;
                if (kind == GrindAreaKind.Map)
                {
                    if (!_maps.TryGetValue(areaHash, out var run))
                    {
                        var zone = ZoneGuide.Shared.Area(areaCode);
                        var name = !string.IsNullOrWhiteSpace(areaName) ? areaName! :
                            zone is { Name.Length: > 0 } z ? z.Name : areaCode;
                        var level = areaLevel > 0 ? areaLevel : zone?.Level ?? 0;
                        run = new MapRun { Hash = areaHash, Code = areaCode, Name = name, Level = level, Visits = 1 };
                        _maps[areaHash] = run;
                        _mapOrder.Add(areaHash);
                    }
                    else
                    {
                        run.Visits++;
                        if (run.Code.Length == 0 && !string.IsNullOrWhiteSpace(areaCode)) run.Code = areaCode;
                        if (run.Name.Length == 0 && !string.IsNullOrWhiteSpace(areaCode)) run.Name = areaCode;
                        if (run.Level <= 0 && areaLevel > 0) run.Level = areaLevel;
                    }
                }
            }

            var uniqueFloor = FloorValue(floor, "Uniques");
            var currencyFloor = FloorValue(floor, "Currency");
            var otherFloor = FloorValue(floor, "Other");
            var minQty = Math.Max(0, minQuantity);
            var contextChanged = priceRevision != _seenPriceRevision ||
                uniqueFloor != _seenUniqueFloor || currencyFloor != _seenCurrencyFloor ||
                otherFloor != _seenOtherFloor || minQty != _seenMinQuantity;
            if (contextChanged)
            {
                _seenPriceRevision = priceRevision;
                _seenUniqueFloor = uniqueFloor;
                _seenCurrencyFloor = currencyFloor;
                _seenOtherFloor = otherFloor;
                _seenMinQuantity = minQty;
            }

            if (_activeKind != GrindAreaKind.Map || !_maps.TryGetValue(_activeHash, out var map))
            {
                if (contextChanged) RepriceAllLocked(price);
                return;
            }

            List<DropEntry>? needReprice = null;
            if (items is { Count: > 0 })
            {
                foreach (var obs in items)
                {
                    if (obs is null) continue;
                    var stack = Math.Max(1, obs.Stack);
                    var baseName = obs.Name ?? "";
                    var art = obs.Art;
                    if (!map.Drops.TryGetValue(obs.Id, out var entry))
                    {
                        entry = new DropEntry
                        {
                            Id = obs.Id, BaseName = baseName, Art = art, Identified = obs.Identified,
                            Rarity = obs.Rarity, Stack = stack,
                        };
                        map.Drops[obs.Id] = entry;
                        (needReprice ??= new()).Add(entry);
                        continue;
                    }
                    var identityChanged = !string.Equals(entry.BaseName, baseName, StringComparison.Ordinal) ||
                        !string.Equals(entry.Art, art, StringComparison.Ordinal) ||
                        entry.Identified != obs.Identified || entry.Rarity != obs.Rarity;
                    if (identityChanged)
                    {
                        RemoveContributionLocked(map, entry);
                        entry.BaseName = baseName;
                        entry.Art = art;
                        entry.Identified = obs.Identified;
                        entry.Rarity = obs.Rarity;
                        entry.Stack = stack;
                        (needReprice ??= new()).Add(entry);
                    }
                    else if (entry.Stack != stack)
                    {
                        if (!entry.Priced)
                        {
                            entry.Stack = stack;
                            continue;
                        }
                        var newTotal = entry.UnitEx * stack;
                        if (double.IsFinite(newTotal))
                        {
                            map.PricedTotalEx += newTotal - entry.TotalEx;
                            entry.TotalEx = newTotal;
                            entry.Stack = stack;
                        }
                        else
                        {
                            RemoveContributionLocked(map, entry);
                            entry.Stack = stack;
                            (needReprice ??= new()).Add(entry);
                        }
                    }
                }
            }

            if (contextChanged) RepriceAllLocked(price);
            else if (needReprice is not null)
                foreach (var entry in needReprice) RepriceEntryLocked(map, entry, price);
        }
    }

    /// <summary>Stop the live timer without changing the current area/run (not in game / disabled).</summary>
    public void Pause(long nowMs)
    {
        lock (_gate)
        {
            _paused = true;
            _hasTick = true;
            _lastMs = nowMs;
        }
    }

    /// <summary>Clear the current session. Safe from any thread; the current area restarts fresh.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _maps.Clear();
            _mapOrder.Clear();
            _leftOrder.Clear();
            _activeHash = 0;
            _activeKind = GrindAreaKind.Other;
            _hasActive = false;
            _lastMs = 0;
            _hasTick = false;
            _paused = true;
            _overallMs = 0;
            _townHideoutMs = 0;
            _otherMs = 0;
            _seenPriceRevision = long.MinValue;
            _seenUniqueFloor = -1;
            _seenCurrencyFloor = -1;
            _seenOtherFloor = -1;
            _seenMinQuantity = int.MinValue;
        }
    }

    /// <summary>Full snapshot for the API/dashboard (sorts rows/top drops; not for per-frame rendering).</summary>
    public GrindSnapshot Snapshot(long nowMs)
    {
        lock (_gate)
        {
            var liveDelta = LiveDeltaLocked(nowMs);
            var overall = _overallMs + liveDelta;
            var mapMs = 0L;
            var totalLoot = 0.0;
            foreach (var run in _maps.Values)
            {
                mapMs += run.DurationMs;
                totalLoot += run.PricedTotalEx;
            }
            if (_hasActive && _activeKind == GrindAreaKind.Map) mapMs += liveDelta;
            var town = _townHideoutMs + (_hasActive && _activeKind == GrindAreaKind.TownHideout ? liveDelta : 0);
            var other = _otherMs + (_hasActive && _activeKind == GrindAreaKind.Other ? liveDelta : 0);

            var rows = new List<GrindMapRow>(_mapOrder.Count);
            var byHash = new Dictionary<uint, GrindMapRow>();
            GrindMapRow? activeRow = null;
            foreach (var hash in _mapOrder)
            {
                if (!_maps.TryGetValue(hash, out var run)) continue;
                var isActive = _hasActive && _activeKind == GrindAreaKind.Map && _activeHash == hash;
                var row = BuildRow(run, run.DurationMs + (isActive ? liveDelta : 0), isActive);
                rows.Add(row);
                byHash[hash] = row;
                if (isActive) activeRow = row;
            }

            GrindMapRow? last = null;
            for (var i = _leftOrder.Count - 1; i >= 0; i--)
                if (byHash.TryGetValue(_leftOrder[i], out var candidate))
                {
                    last = candidate;
                    break;
                }

            GrindMapRow? best = null;
            foreach (var row in rows)
                if (best is null || row.ValueExalted > best.ValueExalted)
                    best = row;

            var top = AggregateTop(rows.SelectMany(r => _maps[r.Hash].Drops.Values), SessionTopDrops);
            return new GrindSnapshot(
                OverallMs: overall,
                MapMs: mapMs,
                TownHideoutMs: town,
                OtherMs: other,
                VisitedMaps: _maps.Count,
                ActiveMap: activeRow,
                Maps: rows,
                TotalLootExalted: totalLoot,
                ExPerHourMap: PerHour(totalLoot, mapMs),
                ExPerHourOverall: PerHour(totalLoot, overall),
                LastMap: last,
                BestMap: best,
                TopDrops: top);
        }
    }

    /// <summary>
    /// Cheap live summary for the HUD: no row sorting, no top-drop aggregation, no per-frame Snapshot.
    /// </summary>
    public GrindLiveSummary LiveSummary(long nowMs)
    {
        lock (_gate)
        {
            var liveDelta = LiveDeltaLocked(nowMs);
            var mapMs = 0L;
            var total = 0.0;
            foreach (var run in _maps.Values)
            {
                mapMs += run.DurationMs;
                total += run.PricedTotalEx;
            }
            if (_hasActive && _activeKind == GrindAreaKind.Map) mapMs += liveDelta;
            var overall = _overallMs + liveDelta;
            MapRun? active = null;
            if (_hasActive && _activeKind == GrindAreaKind.Map)
                _maps.TryGetValue(_activeHash, out active);
            return new GrindLiveSummary(
                HasActiveMap: active is not null,
                MapName: active?.Name ?? "",
                MapCode: active?.Code ?? "",
                ActiveMapDurationMs: active is not null ? active.DurationMs + liveDelta : 0,
                ActiveMapValueExalted: active?.PricedTotalEx ?? 0,
                SessionValueExalted: total,
                MapMs: mapMs,
                OverallMs: overall,
                ExPerHourMap: PerHour(total, mapMs),
                ExPerHourOverall: PerHour(total, overall));
        }
    }

    /// <summary>Preformat the immutable HUD snapshot from cheap live totals (world rate, not per frame).</summary>
    public static GrindHudSnapshot BuildHud(GrindLiveSummary live, PriceBook prices) => new(
        HasActiveMap: live.HasActiveMap,
        Title: live.MapName,
        TimeText: FormatDuration(live.ActiveMapDurationMs),
        ValueSeenText: FormatLootValue(prices, live.ActiveMapValueExalted),
        SessionRateText: FormatExPerHour(prices, live.ExPerHourOverall));

    /// <summary>
    /// HUD visibility policy: optional, only in game with an active tracked map, and hidden when
    /// disabled or behind the Atlas or any recognized major game panel/reward panel.
    /// </summary>
    public static bool HudVisible(bool enabled, bool showHud, bool inGame, bool atlasOpen,
        GamePanelKind openPanels, bool hasActiveMap) =>
        enabled && showHud && inGame && hasActiveMap && !atlasOpen && openPanels == GamePanelKind.None;

    private long LiveDeltaLocked(long nowMs) =>
        _hasActive && !_paused && _hasTick ? Math.Max(0, nowMs - _lastMs) : 0;

    private void MarkLeftLocked(uint hash)
    {
        _leftOrder.Remove(hash);
        _leftOrder.Add(hash);
    }

    private void AddElapsedLocked(long delta)
    {
        if (delta <= 0 || !_hasActive) return;
        _overallMs += delta;
        switch (_activeKind)
        {
            case GrindAreaKind.Map when _maps.TryGetValue(_activeHash, out var run):
                run.DurationMs += delta;
                break;
            case GrindAreaKind.Map:
                _otherMs += delta;
                break;
            case GrindAreaKind.TownHideout:
                _townHideoutMs += delta;
                break;
            case GrindAreaKind.Other:
                _otherMs += delta;
                break;
        }
    }

    private static double FloorValue(Func<string, double> floor, string group)
    {
        try
        {
            var value = floor(group);
            return double.IsFinite(value) && value >= 0 ? value : 0;
        }
        catch
        {
            return 0;
        }
    }

    private void RepriceAllLocked(Func<GroundItemObservation, PriceResult?> price)
    {
        foreach (var run in _maps.Values)
            foreach (var entry in run.Drops.Values)
                RepriceEntryLocked(run, entry, price);
    }

    private void RepriceEntryLocked(MapRun run, DropEntry entry, Func<GroundItemObservation, PriceResult?> price)
    {
        RemoveContributionLocked(run, entry);
        PriceResult? quote = null;
        try
        {
            quote = price(new GroundItemObservation(entry.Id,
                entry.BaseName.Length > 0 ? entry.BaseName : null, entry.Art, entry.Identified,
                entry.Rarity, entry.Stack));
        }
        catch
        {
            quote = null;
        }

        entry.UnitEx = 0;
        entry.TotalEx = 0;
        entry.Priced = false;
        entry.Thin = false;
        entry.Group = "Other";
        entry.Name = quote?.Name is { Length: > 0 } resolved
            ? resolved
            : !string.IsNullOrWhiteSpace(entry.BaseName) ? entry.BaseName
            : entry.Art ?? "Unknown";

        if (quote is not PriceResult pr || !double.IsFinite(pr.Exalted) || pr.Exalted <= 0) return;
        var group = CategoryGroup(pr.Category);
        var min = group == "Uniques" ? _seenUniqueFloor
            : group == "Currency" ? _seenCurrencyFloor : _seenOtherFloor;
        if (!double.IsFinite(min) || min < 0) min = 0;
        if (pr.Exalted < min) return;
        var total = pr.Exalted * entry.Stack;
        if (!double.IsFinite(total)) return;
        entry.Group = group;
        entry.UnitEx = pr.Exalted;
        entry.TotalEx = total;
        entry.Priced = true;
        entry.Thin = pr.LowConfidence(_seenMinQuantity);
        run.PricedCount++;
        run.PricedTotalEx += total;
    }

    private static void RemoveContributionLocked(MapRun run, DropEntry entry)
    {
        if (entry.Priced)
        {
            run.PricedCount = Math.Max(0, run.PricedCount - 1);
            run.PricedTotalEx -= entry.TotalEx;
            if (Math.Abs(run.PricedTotalEx) < 1e-9) run.PricedTotalEx = 0;
        }
        entry.Priced = false;
        entry.UnitEx = 0;
        entry.TotalEx = 0;
        entry.Thin = false;
    }

    private static GrindMapRow BuildRow(MapRun run, long durationMs, bool active)
    {
        return new GrindMapRow(run.Hash, run.Name, run.Code, run.Level, Math.Max(0, durationMs),
            run.PricedCount, run.PricedTotalEx, active, run.Visits > 1, run.Visits,
            AggregateTop(run.Drops.Values, MapTopDrops));
    }

    private static IReadOnlyList<GrindDropSummary> AggregateTop(IEnumerable<DropEntry> drops, int max)
    {
        return drops.Where(d => d.Priced && d.TotalEx > 0)
            .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new GrindDropSummary(g.First().Name,
                (int)Math.Min(int.MaxValue, g.Sum(d => (long)d.Stack)),
                g.Sum(d => d.TotalEx), g.Any(d => d.Thin)))
            .OrderByDescending(d => d.Exalted)
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .ToArray();
    }

    /// <summary>Compact Exalted text for grind rows/totals: a true zero is "0ex", while unavailable
    /// or invalid prices stay empty (PriceBook.Format returns empty for non-positive values).</summary>
    public static string FormatLootValue(PriceBook prices, double exalted, bool thin = false)
    {
        var text = double.IsFinite(exalted) && exalted == 0 ? "0ex" : prices.Format(exalted);
        if (text.Length == 0) return "";
        return thin ? text + " ?" : text;
    }

    /// <summary>Hourly rate text: a true zero is "0ex/h" (never a blank "/h").</summary>
    public static string FormatExPerHour(PriceBook prices, double exalted)
    {
        var text = FormatLootValue(prices, exalted);
        return text.Length == 0 ? "" : text + "/h";
    }

    /// <summary>Compact duration text used by the HUD (floors partial seconds, matching the dashboard).</summary>
    public static string FormatDuration(long ms)
    {
        var totalSec = Math.Max(0, ms) / 1000;
        var h = totalSec / 3600;
        var m = (totalSec % 3600) / 60;
        var s = totalSec % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
    }

    private static double PerHour(double exalted, long ms) =>
        ms > 0 && double.IsFinite(exalted) ? exalted * 3_600_000.0 / ms : 0;
}
