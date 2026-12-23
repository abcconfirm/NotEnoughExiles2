using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>"You can move on" cues beside the Ritual prompts: a defeated boss, a finished map and a valuable drop.
/// Consumes the existing entity list only.</summary>
public sealed class MapCues
{
    public const string BossText = "Boss defeated · You can move on";
    public const string MapDoneText = "Map done · Boss and all known altars finished";
    public const string LootPrefix = "Valuable drop · ";
    public const long DurationMs = 4000;
    public const long MapDoneDurationMs = 5000;   // outlasts the "Ritual complete" prompt it replaces
    public const long BossConfirmMs = 1500;   // phase changes can show 0 life for a moment
    private const float SameFightGrid = 120f;
    private const float BossRoomGrid = 120f;
    private const int MaxMaps = 64;

    /// <summary>Kept per map instance, so a trip through a portal neither forgets nor repeats anything.</summary>
    private sealed class MapProgress
    {
        public bool BossDead, Announced;
        public readonly HashSet<NumVec2> OpenAltars = new(), DoneAltars = new();
    }

    private uint _areaHash;
    private readonly HashSet<uint> _aliveBosses = new();
    private readonly Dictionary<uint, (long Since, NumVec2 Grid, bool MapBoss)> _deadSince = new();
    private readonly HashSet<uint> _announcedDrops = new();
    private readonly Dictionary<uint, MapProgress> _maps = new();
    private bool _mapDonePending;
    private GuidancePrompt? _prompt;

    /// <param name="valueDrop">Name and total Exalted value of a priced drop worth considering, else null.</param>
    /// <param name="altars">Known Ritual altars, or null outside maps.</param>
    /// <param name="bossRooms">Centres of the boss rooms found in this map.</param>
    public GuidancePrompt? Update(uint areaHash, long nowMs, GuidanceSettings settings, bool suppressed,
        IReadOnlyList<Poe2Live.EntityDot> entities, Func<Poe2Live.EntityDot, (string Name, double Exalted)?> valueDrop,
        IReadOnlyList<GuidedPlay.RitualMarker>? altars = null, IReadOnlyList<NumVec2>? bossRooms = null)
    {
        if (!settings.Enabled || areaHash != _areaHash)
        {
            _areaHash = areaHash;
            _aliveBosses.Clear();
            _deadSince.Clear();
            _announcedDrops.Clear();
            _mapDonePending = false;
            _prompt = null;
            if (!settings.Enabled) { _maps.Clear(); return null; }
        }
        if (suppressed || nowMs >= _prompt?.ExpiresAtMs) _prompt = null;

        var bossDied = UpdateBosses(nowMs, entities, bossRooms ?? [], out var mapBossDied);
        if (altars != null) UpdateMapDone(areaHash, altars, mapBossDied);
        if (!settings.MapDone) _mapDonePending = false;
        // A cue that comes due behind an open panel waits until it closes.
        if (_mapDonePending && !suppressed)
        {
            _mapDonePending = false;
            _maps[areaHash].Announced = true;
            _prompt = new GuidancePrompt(GuidancePromptKind.MapDone, MapDoneText, nowMs + MapDoneDurationMs);
        }
        else if (bossDied && settings.BossDefeated && !suppressed)
            _prompt = new GuidancePrompt(GuidancePromptKind.Boss, BossText, nowMs + DurationMs);
        // Drops found while a panel hides prompts stay unannounced until it closes.
        else if (settings.ValuableDrops && !suppressed && _prompt is null)
            UpdateDrops(nowMs, settings.LootMinEx, entities, valueDrop);
        return _prompt;
    }

    /// <summary>Only a boss death or an altar completion seen just now can finish the map, so starting the
    /// overlay halfway or walking past an old altar never does.</summary>
    private void UpdateMapDone(uint areaHash, IReadOnlyList<GuidedPlay.RitualMarker> altars, bool mapBossDied)
    {
        if (!_maps.TryGetValue(areaHash, out var map))
        {
            if (_maps.Count >= MaxMaps) _maps.Clear();
            _maps[areaHash] = map = new();
        }
        var progress = mapBossDied;
        map.BossDead |= mapBossDied;
        // Two markers share each altar and only one of them reports completion.
        foreach (var altar in altars)
            if (altar.IconComplete)
            {
                map.DoneAltars.Add(altar.Grid);
                progress |= map.OpenAltars.Remove(altar.Grid);
            }
        foreach (var altar in altars)
            if (!map.DoneAltars.Contains(altar.Grid) && map.OpenAltars.Add(altar.Grid))
                map.Announced = _mapDonePending = false;   // a newly found altar means the map was not done yet
        if (progress && !map.Announced && map.BossDead && map.DoneAltars.Count > 0 && map.OpenAltars.Count == 0)
            _mapDonePending = true;
    }

    /// <summary>A unique that died in the boss room. Without a known room only its path can tell.</summary>
    private static bool IsMapBoss(Poe2Live.EntityDot e, IReadOnlyList<NumVec2> bossRooms) =>
        !e.Metadata.Contains("/League", StringComparison.OrdinalIgnoreCase) &&
        (bossRooms.Count > 0
            ? bossRooms.Any(room => NumVec2.Distance(room, e.Grid) <= BossRoomGrid)
            : e.Metadata.Contains("Boss", StringComparison.OrdinalIgnoreCase));

    /// <summary>True once per unique enemy that was seen alive and then stayed dead.</summary>
    private bool UpdateBosses(long nowMs, IReadOnlyList<Poe2Live.EntityDot> entities, IReadOnlyList<NumVec2> bossRooms,
        out bool mapBossDied)
    {
        List<NumVec2>? fighting = null;
        List<(NumVec2 Grid, bool MapBoss)>? confirmed = null;
        foreach (var e in entities)
        {
            if (e.Category != Poe2Live.EntityCategory.Monster || e.Rarity != Poe2Live.Rarity.Unique || !e.HasLife || e.IsFriendly) continue;
            if (e.IsAlive)
            {
                _aliveBosses.Add(e.Id);
                _deadSince.Remove(e.Id);
                // Untouched statues and dormant copies must not hold the cue back.
                if (e.HpCur < e.HpMax) (fighting ??= []).Add(e.Grid);
            }
            else if (_aliveBosses.Remove(e.Id)) _deadSince[e.Id] = (nowMs, e.Grid, IsMapBoss(e, bossRooms));
        }
        // The body can disappear before the wait is over, so this does not need the entity any more.
        foreach (var (id, (since, grid, mapBoss)) in _deadSince)
            if (nowMs - since >= BossConfirmMs)
            {
                _deadSince.Remove(id);
                (confirmed ??= []).Add((grid, mapBoss));
            }
        // With a second wounded boss close by, its own death ends the fight.
        confirmed?.RemoveAll(dead => fighting?.Any(f => NumVec2.Distance(f, dead.Grid) <= SameFightGrid) == true);
        mapBossDied = confirmed?.Any(dead => dead.MapBoss) == true;
        return confirmed is { Count: > 0 };
    }

    private void UpdateDrops(long nowMs, double minEx, IReadOnlyList<Poe2Live.EntityDot> entities,
        Func<Poe2Live.EntityDot, (string Name, double Exalted)?> valueDrop)
    {
        (string Name, double Exalted)? best = null;
        foreach (var e in entities)
        {
            if (e.ItemArt is not { Length: > 0 } && e.ItemName is not { Length: > 0 }) continue;
            if (_announcedDrops.Contains(e.Id) || valueDrop(e) is not { } drop || drop.Exalted < minEx) continue;
            _announcedDrops.Add(e.Id);
            if (best is null || drop.Exalted > best.Value.Exalted) best = drop;
        }
        if (best is { } found)
            _prompt = new GuidancePrompt(GuidancePromptKind.Loot, LootPrefix + found.Name, nowMs + DurationMs);
    }

    /// <summary>The finished map already covers the altar that finished it, so its own prompt stays silent.</summary>
    public static bool Replaces(GuidancePrompt? cue) => cue is { Kind: GuidancePromptKind.MapDone };

    /// <summary>What the voice says for a prompt. Short, so it works while looking at another screen.</summary>
    public static string Spoken(GuidancePrompt prompt) => prompt.Kind switch
    {
        GuidancePromptKind.Completion => "Ritual complete. You can move on.",
        GuidancePromptKind.Approach => "Altar nearby.",
        GuidancePromptKind.Boss => "Boss defeated. You can move on.",
        GuidancePromptKind.MapDone => "Map done. Boss and all known altars finished.",
        GuidancePromptKind.Range => "You are leaving the Ritual.",
        _ => prompt.Text.Replace(" · ", ". "),
    };
}
