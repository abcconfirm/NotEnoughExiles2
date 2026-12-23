using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>Announces the blue spirits that lead through the Crux of Nothingness maze to the boss portal.
/// One waits motionless at each maze node and flies ahead once the player comes close, so movement means "follow me".
/// Consumes the existing entity list only.</summary>
public sealed class SpiritGuide
{
    public const string SpiritMetadata = "LeagueAzmeri/GuidingLight/GuidingLightDaemonMaze";
    public const string PortalMetadata = "MiscellaneousObjects/PortalToggleableReverseVoodooKing";
    public const string Text = "Follow the blue spirit";
    public const long DurationMs = 4000;
    public const float MovedGrid = 3f;
    public const float NearGrid = 80f;   // a party member's spirit elsewhere in the maze is not yours

    private uint _areaHash;
    private readonly Dictionary<uint, NumVec2> _start = new();
    private readonly HashSet<uint> _announced = new();
    private GuidancePrompt? _prompt;

    public static bool IsSpirit(string metadata) => metadata.Contains(SpiritMetadata, StringComparison.OrdinalIgnoreCase);

    public GuidancePrompt? Update(uint areaHash, long nowMs, GuidanceSettings settings, bool suppressed,
        NumVec2 player, IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        if (areaHash != _areaHash)
        {
            _areaHash = areaHash;
            _start.Clear();
            _announced.Clear();
            _prompt = null;
        }
        var show = settings is { Enabled: true, SpiritGuide: true } && !suppressed;
        if (!show || nowMs >= _prompt?.ExpiresAtMs) _prompt = null;
        foreach (var e in entities)
        {
            if (!e.IsAlive || !IsSpirit(e.Metadata)) continue;
            // Positions are tracked while a panel is open, so a spirit that set off meanwhile is announced afterwards.
            if (_start.TryAdd(e.Id, e.Grid) || !show || _announced.Contains(e.Id)) continue;
            if (NumVec2.Distance(_start[e.Id], e.Grid) < MovedGrid || NumVec2.Distance(player, e.Grid) > NearGrid) continue;
            _announced.Add(e.Id);
            _prompt = new GuidancePrompt(GuidancePromptKind.Spirit, Text, nowMs + DurationMs);
        }
        return _prompt;
    }
}
