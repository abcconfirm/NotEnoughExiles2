using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>One urgent warning per drop of life, or of energy shield when that is the real pool.
/// Render thread only; consumes the vitals that are already read.</summary>
public sealed class LowLifeWarning
{
    public const string LifeText = "LOW LIFE";
    public const string ShieldText = "LOW ENERGY SHIELD";
    public const int ConfirmReads = 3;       // about 100-150 ms at the 30 Hz vitals rate
    public const int HysteresisPercent = 10;
    public const long CooldownMs = 8000;
    public const long SettleMs = 2000;       // after an area load, respawn or read gap
    public const long DurationMs = 3000;
    private const long ReadGapMs = 1000;

    private uint _areaHash;
    private long _lastReadMs = -ReadGapMs - 1, _settledAtMs, _nextWarningMs;
    private int _low, _healthy, _dead;
    private bool _armed, _warned;
    private GuidancePrompt? _prompt;

    /// <param name="areaHash">0 while the area is not known yet.</param>
    /// <param name="vitals">Null when nothing new was read this frame.</param>
    public GuidancePrompt? Update(uint areaHash, bool combatArea, long nowMs, CharacterSettings settings, Poe2Live.Vitals? vitals)
    {
        if (!settings.Enabled || !settings.LowLife || (areaHash != 0 && (areaHash != _areaHash || !combatArea)))
        {
            _areaHash = areaHash;
            Reset(nowMs);
        }
        if (nowMs >= _prompt?.ExpiresAtMs) _prompt = null;
        if (!settings.Enabled || !settings.LowLife || !combatArea || areaHash == 0 || vitals is not { } v) return _prompt;

        if (nowMs - _lastReadMs > ReadGapMs) Reset(nowMs);
        _lastReadMs = nowMs;
        if (v.HpCur <= 0)
        {
            if (++_dead >= 2) Reset(nowMs);   // a single zero can be a bad read
            return _prompt;
        }
        _dead = 0;

        // Chaos Inoculation leaves 1 life; low-life builds reserve most of theirs behind a large shield.
        var shield = v.EsUnreserved > 1 && v.HpUnreserved * 10L < v.EsUnreserved;
        var (current, pool) = shield ? (v.EsCur, v.EsUnreserved) : (v.HpCur, v.HpUnreserved);
        if (nowMs < _settledAtMs || pool is <= 1 or > 10_000_000 || current < 0) return _prompt;

        var percent = 100f * current / pool;
        var rearm = _warned ? Math.Min(95, settings.LowLifePercent + HysteresisPercent) : settings.LowLifePercent;
        _low = percent < settings.LowLifePercent ? _low + 1 : 0;
        _healthy = percent >= rearm ? _healthy + 1 : 0;
        if (_healthy >= ConfirmReads)
        {
            _armed = true;
            _prompt = null;
        }
        if (_armed && _low >= ConfirmReads && nowMs >= _nextWarningMs)
        {
            _armed = false;
            _warned = true;
            _nextWarningMs = nowMs + CooldownMs;
            _prompt = new GuidancePrompt(GuidancePromptKind.Danger, shield ? ShieldText : LifeText, nowMs + DurationMs);
        }
        return _prompt;
    }

    public static string Spoken(GuidancePrompt prompt) => prompt.Text == ShieldText ? "Low shield!" : "Low life!";

    private void Reset(long nowMs)
    {
        _settledAtMs = nowMs + SettleMs;
        _low = _healthy = _dead = 0;
        _armed = _warned = false;
        _prompt = null;
    }
}
