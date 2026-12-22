using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using NumVec2 = System.Numerics.Vector2;

namespace POE2Radar.Overlay.Navigation;

/// <summary>"You can move on" cues beside the Ritual prompts: a defeated boss and a valuable drop.
/// Consumes the existing entity list only.</summary>
public sealed class MapCues
{
    public const string BossText = "Boss defeated · You can move on";
    public const string LootPrefix = "Valuable drop · ";
    public const long DurationMs = 4000;
    public const long BossConfirmMs = 1500;   // phase changes can show 0 life for a moment
    private const float SameFightGrid = 120f;

    private uint _areaHash;
    private readonly HashSet<uint> _aliveBosses = new();
    private readonly Dictionary<uint, (long Since, NumVec2 Grid)> _deadSince = new();
    private readonly HashSet<uint> _announcedDrops = new();
    private GuidancePrompt? _prompt;

    /// <param name="valueDrop">Name and total Exalted value of a priced drop worth considering, else null.</param>
    public GuidancePrompt? Update(uint areaHash, long nowMs, GuidanceSettings settings, bool suppressed,
        IReadOnlyList<Poe2Live.EntityDot> entities, Func<Poe2Live.EntityDot, (string Name, double Exalted)?> valueDrop)
    {
        if (!settings.Enabled || areaHash != _areaHash)
        {
            _areaHash = areaHash;
            _aliveBosses.Clear();
            _deadSince.Clear();
            _announcedDrops.Clear();
            _prompt = null;
            if (!settings.Enabled) return null;
        }
        if (suppressed || nowMs >= _prompt?.ExpiresAtMs) _prompt = null;

        if (UpdateBosses(nowMs, entities) && settings.BossDefeated && !suppressed)
            _prompt = new GuidancePrompt(GuidancePromptKind.Boss, BossText, nowMs + DurationMs);
        // Drops found while a panel hides prompts stay unannounced until it closes.
        else if (settings.ValuableDrops && !suppressed && _prompt is null)
            UpdateDrops(nowMs, settings.LootMinEx, entities, valueDrop);
        return _prompt;
    }

    /// <summary>True once per unique enemy that was seen alive and then stayed dead.</summary>
    private bool UpdateBosses(long nowMs, IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        List<NumVec2>? fighting = null, confirmed = null;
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
            else if (_aliveBosses.Remove(e.Id)) _deadSince[e.Id] = (nowMs, e.Grid);
        }
        // The body can disappear before the wait is over, so this does not need the entity any more.
        foreach (var (id, (since, grid)) in _deadSince)
            if (nowMs - since >= BossConfirmMs)
            {
                _deadSince.Remove(id);
                (confirmed ??= []).Add(grid);
            }
        // With a second wounded boss close by, its own death ends the fight.
        return confirmed?.Any(dead => fighting?.Any(f => NumVec2.Distance(f, dead) <= SameFightGrid) != true) == true;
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

    /// <summary>What the voice says for a prompt. Short, so it works while looking at another screen.</summary>
    public static string Spoken(GuidancePrompt prompt) => prompt.Kind switch
    {
        GuidancePromptKind.Completion => "Ritual complete. You can move on.",
        GuidancePromptKind.Approach => "Altar nearby.",
        GuidancePromptKind.Boss => "Boss defeated. You can move on.",
        _ => prompt.Text.Replace(" · ", ". "),
    };
}
