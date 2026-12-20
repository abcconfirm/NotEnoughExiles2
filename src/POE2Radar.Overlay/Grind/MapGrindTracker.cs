using POE2Radar.Core.Game;
using POE2Radar.Overlay.Pricing;

namespace POE2Radar.Overlay.Grind;

public enum GrindAreaKind { Map, TownHideout, Other }

/// <summary>A ground item observed on the world walk. <see cref="Id"/> is the entity id.</summary>
public sealed record GroundItemObservation(uint Id, string? Name, string? Art, bool Identified,
    Poe2Live.Rarity Rarity, int Stack = 1);

public sealed record GrindDropSummary(string Name, int Stack, double Exalted, bool Thin);

public sealed record GrindMapRow(uint Hash, string Name, string Code, int Level, long DurationMs,
    int ItemCount, double ValueExalted, bool Active, bool Completed,
    IReadOnlyList<GrindDropSummary> TopDrops);

public sealed record GrindSnapshot(
    long OverallMs, long MapMs, long TownHideoutMs, long OtherMs, int CompletedMaps,
    GrindMapRow? ActiveMap, IReadOnlyList<GrindMapRow> Maps, double TotalLootExalted,
    double ExPerHourMap, double ExPerHourOverall,
    GrindMapRow? LastMap, GrindMapRow? BestMap, IReadOnlyList<GrindDropSummary> TopDrops);

/// <summary>
/// In-memory map/session grind stats. Time is accumulated per area hash; only endgame Map* codes
/// are runs, while towns/hideouts are excluded from map rows and counted separately. Loot is what
/// was seen on the ground (distinct priced entities by id), not stash deltas or sales. All public
/// members are thread-safe for the API/dashboard readers and reset.
/// </summary>
public sealed class MapGrindTracker
{
    private const int MapTopDrops = 3;
    private const int SessionTopDrops = 5;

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
        public bool Completed;
        public readonly Dictionary<uint, DropEntry> Drops = new();
    }

    private readonly object _gate = new();
    private readonly Dictionary<uint, MapRun> _maps = new();
    private readonly List<uint> _mapOrder = new();
    private readonly List<uint> _completionOrder = new();
    private readonly Dictionary<uint, long> _hashMs = new();
    private uint _activeHash;
    private GrindAreaKind _activeKind;
    private bool _hasActive;
    private long _lastMs;
    private bool _hasTick;
    private bool _paused = true;
    private long _overallMs;
    private long _townHideoutMs;
    private long _otherMs;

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
    public static string CategoryGroup(string category)
    {
        if (category.StartsWith("Unique", StringComparison.OrdinalIgnoreCase)) return "Uniques";
        return category switch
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

    /// <summary>
    /// World-thread update. <paramref name="nowMs"/> is a monotonic millisecond clock (e.g.
    /// Environment.TickCount64). <paramref name="price"/> resolves the same ground item identity
    /// the ground overlay uses; <paramref name="floor"/> is the existing per-group Exalted floor.
    /// </summary>
    public void Update(uint areaHash, string areaCode, string? areaName, int areaLevel,
        IReadOnlyList<GroundItemObservation>? items, long nowMs, bool enabled,
        Func<GroundItemObservation, PriceResult?> price, Func<string, double> floor, int minQuantity = 0)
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
                if (_hasActive && _activeKind == GrindAreaKind.Map &&
                    _maps.TryGetValue(_activeHash, out var previous) && !previous.Completed)
                {
                    previous.Completed = true;
                    _completionOrder.Add(_activeHash);
                }
                _activeHash = areaHash;
                _activeKind = kind;
                _hasActive = true;
                if (kind == GrindAreaKind.Map && !_maps.ContainsKey(areaHash))
                {
                    var zone = ZoneGuide.Shared.Area(areaCode);
                    var name = !string.IsNullOrWhiteSpace(areaName) ? areaName! :
                        zone is { Name.Length: > 0 } z ? z.Name : areaCode;
                    var level = areaLevel > 0 ? areaLevel : zone?.Level ?? 0;
                    _maps[areaHash] = new MapRun { Hash = areaHash, Code = areaCode, Name = name, Level = level };
                    _mapOrder.Add(areaHash);
                }
            }

            if (_activeKind != GrindAreaKind.Map || !_maps.TryGetValue(_activeHash, out var map)) return;

            if (items is { Count: > 0 })
            {
                foreach (var obs in items)
                {
                    if (obs is null) continue;
                    if (!map.Drops.TryGetValue(obs.Id, out var entry))
                    {
                        entry = new DropEntry { Id = obs.Id };
                        map.Drops[obs.Id] = entry;
                    }
                    if (!string.IsNullOrWhiteSpace(obs.Name)) entry.BaseName = obs.Name!;
                    if (!string.IsNullOrWhiteSpace(obs.Art)) entry.Art = obs.Art;
                    entry.Rarity = obs.Rarity;
                    entry.Identified = obs.Identified;
                    entry.Stack = Math.Max(1, obs.Stack);
                }
            }

            // Re-price every seen entry each tick so a later-loaded or changed price/stack/floor
            // updates the same entity-id entry (including after the drop left the ground list).
            foreach (var entry in map.Drops.Values) Reprice(entry, price, floor, minQuantity);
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
            _completionOrder.Clear();
            _hashMs.Clear();
            _activeHash = 0;
            _activeKind = GrindAreaKind.Other;
            _hasActive = false;
            _lastMs = 0;
            _hasTick = false;
            _paused = true;
            _overallMs = 0;
            _townHideoutMs = 0;
            _otherMs = 0;
        }
    }

    public GrindSnapshot Snapshot(long nowMs)
    {
        lock (_gate)
        {
            var liveDelta = _hasActive && !_paused && _hasTick ? Math.Max(0, nowMs - _lastMs) : 0;
            var overall = _overallMs + liveDelta;
            var mapMs = 0L;
            foreach (var run in _maps.Values) mapMs += run.DurationMs;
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
            for (var i = _completionOrder.Count - 1; i >= 0; i--)
                if (byHash.TryGetValue(_completionOrder[i], out var candidate) && candidate.Completed)
                {
                    last = candidate;
                    break;
                }

            GrindMapRow? best = null;
            foreach (var row in rows)
            {
                if (!row.Completed) continue;
                if (best is null || row.ValueExalted > best.ValueExalted ||
                    (row.ValueExalted == best.ValueExalted && row.DurationMs < best.DurationMs))
                    best = row;
            }

            var totalLoot = 0.0;
            foreach (var row in rows) totalLoot += row.ValueExalted;
            var top = AggregateTop(rows.SelectMany(r => _maps[r.Hash].Drops.Values), SessionTopDrops);

            return new GrindSnapshot(
                OverallMs: overall,
                MapMs: mapMs,
                TownHideoutMs: town,
                OtherMs: other,
                CompletedMaps: _completionOrder.Count,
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

    private void AddElapsedLocked(long delta)
    {
        if (delta <= 0 || !_hasActive) return;
        _overallMs += delta;
        _hashMs[_activeHash] = _hashMs.GetValueOrDefault(_activeHash) + delta;
        switch (_activeKind)
        {
            case GrindAreaKind.Map when _maps.TryGetValue(_activeHash, out var run):
                run.DurationMs += delta;
                break;
            case GrindAreaKind.TownHideout:
                _townHideoutMs += delta;
                break;
            case GrindAreaKind.Other:
                _otherMs += delta;
                break;
        }
    }

    private static void Reprice(DropEntry entry, Func<GroundItemObservation, PriceResult?> price,
        Func<string, double> floor, int minQuantity)
    {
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
        var min = floor(group);
        if (!double.IsFinite(min) || min < 0) min = 0;
        if (pr.Exalted < min) return;
        var total = pr.Exalted * entry.Stack;
        if (!double.IsFinite(total)) return;
        entry.Group = group;
        entry.UnitEx = pr.Exalted;
        entry.TotalEx = total;
        entry.Priced = true;
        entry.Thin = pr.LowConfidence(minQuantity);
    }

    private static GrindMapRow BuildRow(MapRun run, long durationMs, bool active)
    {
        var priced = run.Drops.Values.Where(d => d.Priced).ToArray();
        var value = 0.0;
        foreach (var drop in priced) value += drop.TotalEx;
        return new GrindMapRow(run.Hash, run.Name, run.Code, run.Level, Math.Max(0, durationMs),
            priced.Length, value, active, run.Completed, AggregateTop(run.Drops.Values, MapTopDrops));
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

    private static double PerHour(double exalted, long ms) =>
        ms > 0 && double.IsFinite(exalted) ? exalted * 3_600_000.0 / ms : 0;
}
