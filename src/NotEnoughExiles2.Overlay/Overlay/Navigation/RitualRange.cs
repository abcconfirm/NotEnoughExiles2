using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Core.Pathfinding;
using NotEnoughExiles2.Overlay.Config;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>Warns once when the player walks out of range of the active Ritual wisps.
/// Consumes the existing entity list only.</summary>
public sealed class RitualRange
{
    public const string WarningText = "You are leaving the Ritual range";
    public const float GridPerMetre = 10f;
    public const float LeaveMarginGrid = 5f;     // walking along the edge is not leaving
    public const long LeaveConfirmMs = 400;
    public const long CooldownMs = 12000;
    public const long DurationMs = 2500;
    private const float AltarGrid = 150f;

    private uint _areaHash;
    private readonly HashSet<NumVec2> _completedAltars = new();
    private uint? _insideId;      // the wisp the player was last inside
    private long? _outSince;
    private long? _lastWarning;
    private GuidancePrompt? _prompt;

    /// <summary>Invisible carriers of the Ritual range. They never belong on the map.</summary>
    public static bool IsWisp(string metadata) =>
        metadata.Contains("Metadata/Monsters/LeagueRitual/RitualWispDaemon", StringComparison.OrdinalIgnoreCase);

    public GuidancePrompt? Update(uint areaHash, long nowMs, GuidanceSettings settings, bool suppressed,
        NumVec2 player, IReadOnlyList<Poe2Live.EntityDot> wisps, IReadOnlyList<GuidedPlay.RitualMarker> altars)
    {
        if (areaHash != _areaHash)
        {
            _areaHash = areaHash;
            _completedAltars.Clear();
            _insideId = null;
        }
        foreach (var altar in altars)
            if (altar.IconComplete) _completedAltars.Add(altar.Grid);

        Poe2Live.EntityDot? nearest = null;
        var distance = float.MaxValue;
        var insideWispExists = false;
        if (settings is { Enabled: true, RitualRange: true } && !suppressed)
            foreach (var wisp in wisps)
            {
                if (IsFinished(wisp.Grid, altars)) continue;
                insideWispExists |= wisp.Id == _insideId;
                var d = NumVec2.Distance(player, wisp.Grid);
                if (d < distance) { distance = d; nearest = wisp; }
            }
        // Without the wisp the player stood in, its range ended. That is not the player leaving.
        if (!insideWispExists) { _insideId = null; _outSince = null; }
        if (nearest is null) return _prompt = null;

        var radius = settings.RitualRangeMetres * GridPerMetre;
        if (distance <= radius)
        {
            _insideId = nearest.Value.Id;
            _outSince = null;
            return _prompt = null;
        }
        if (nowMs >= _prompt?.ExpiresAtMs) _prompt = null;
        if (_insideId is null) return _prompt;
        if (distance <= radius + LeaveMarginGrid) { _outSince = null; return _prompt; }
        _outSince ??= nowMs;
        if (nowMs - _outSince < LeaveConfirmMs) return _prompt;
        _insideId = null;
        _outSince = null;
        if (_lastWarning is { } last && nowMs - last < CooldownMs) return _prompt;
        _lastWarning = nowMs;
        return _prompt = new GuidancePrompt(GuidancePromptKind.Range, WarningText, nowMs + DurationMs);
    }

    /// <summary>Wisps may outlive their Ritual. Walking away from a completed altar is no warning.</summary>
    private bool IsFinished(NumVec2 wisp, IReadOnlyList<GuidedPlay.RitualMarker> altars)
    {
        NumVec2? nearest = null;
        var best = AltarGrid;
        foreach (var altar in altars)
            if (NumVec2.Distance(wisp, altar.Grid) is var d && d < best) { best = d; nearest = altar.Grid; }
        return nearest is { } grid && _completedAltars.Contains(grid);
    }

    /// <summary>Screen segments of a ground circle. Points behind the camera or far off screen break the
    /// outline instead of drawing a line across the screen.</summary>
    public static void Project(Vector3 centre, float radius, float[] m, float width, float height,
        List<(NumVec2 From, NumVec2 To)> segments)
    {
        const int count = 64;
        NumVec2? previous = null;
        for (var i = 0; i <= count; i++)
        {
            var (sin, cos) = MathF.SinCos(i % count * MathF.Tau / count);
            float x = centre.X + radius * cos, y = centre.Y + radius * sin, z = centre.Z;
            var w = x * m[3] + y * m[7] + z * m[11] + m[15];
            NumVec2? point = null;
            if (w > 0.0001f)
            {
                var p = new NumVec2(((x * m[0] + y * m[4] + z * m[8] + m[12]) / w / 2f + 0.5f) * width,
                    (0.5f - (x * m[1] + y * m[5] + z * m[9] + m[13]) / w / 2f) * height);
                if (p.X >= -width && p.X <= 2 * width && p.Y >= -height && p.Y <= 2 * height) point = p;   // also drops NaN
            }
            if (previous is { } from && point is { } to && NumVec2.Distance(from, to) <= height / 4f)
                segments.Add((from, to));
            previous = point;
        }
    }
}

/// <summary>Ritual circles for one frame, centred on the ground plane at the player's feet.</summary>
public sealed record RitualRangeFrame(IReadOnlyList<Vector3> Centres, float RadiusWorld, bool Inside)
{
    /// <summary>Being inside any one circle counts. Null without an active wisp.</summary>
    public static RitualRangeFrame? Create(List<Vector3> centres, Vector3 player, float metres)
    {
        if (centres.Count == 0 || metres <= 0) return null;
        var radius = metres * RitualRange.GridPerMetre * GridConstants.GridToWorld;
        var inside = centres.Any(c => NumVec2.Distance(new(c.X, c.Y), new(player.X, player.Y)) <= radius);
        return new(centres.ConvertAll(c => new Vector3 { X = c.X, Y = c.Y, Z = player.Z }), radius, inside);
    }
}
