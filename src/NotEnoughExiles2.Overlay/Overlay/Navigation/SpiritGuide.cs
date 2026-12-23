using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using Vector3 = NotEnoughExiles2.Core.Game.Vector3;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>A blue spirit or the boss portal, drawn in the game world. Active means it is leading the player.</summary>
public readonly record struct SpiritMark(Vector3 World, bool Active, bool Portal)
{
    public string Label => Portal ? "Boss portal" : "Blue spirit";
}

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

    /// <summary>Loaded spirits and the portal. Remembered distant entities have no address and no live position.</summary>
    public List<(nint Address, SpiritMark Mark)> Marks(IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        var marks = new List<(nint, SpiritMark)>();
        foreach (var e in entities)
        {
            if (e.Address == 0 || !e.IsAlive) continue;
            var portal = e.Metadata.Contains(PortalMetadata, StringComparison.OrdinalIgnoreCase);
            if (!portal && !IsSpirit(e.Metadata)) continue;
            marks.Add((e.Address, new(e.World, !portal && _start.TryGetValue(e.Id, out var start) &&
                NumVec2.Distance(start, e.Grid) >= MovedGrid, portal)));
        }
        return marks;
    }

    /// <summary>The one mark worth an arrow: the spirit leading now, else the portal, else the nearest waiting spirit.</summary>
    public static SpiritMark? Next(IReadOnlyList<SpiritMark> marks, Vector3 player)
    {
        static int Rank(SpiritMark m) => m.Active ? 0 : m.Portal ? 1 : 2;
        SpiritMark? best = null;
        var bestDistance = 0f;
        foreach (var mark in marks)
        {
            var distance = NumVec2.Distance(new(mark.World.X, mark.World.Y), new(player.X, player.Y));
            if (best is { } b && (Rank(mark), distance).CompareTo((Rank(b), bestDistance)) >= 0) continue;
            best = mark;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>Screen position. A point behind the camera is mirrored, so an arrow to it still points the right way.</summary>
    public static NumVec2 Project(Vector3 p, float[] m, float width, float height, out bool front)
    {
        var w = p.X * m[3] + p.Y * m[7] + p.Z * m[11] + m[15];
        front = w > 0.0001f;
        if (MathF.Abs(w) < 0.0001f) w = -0.0001f;
        float x = (p.X * m[0] + p.Y * m[4] + p.Z * m[8] + m[12]) / w, y = (p.X * m[1] + p.Y * m[5] + p.Z * m[9] + m[13]) / w;
        if (!front) (x, y) = (-x, -y);
        return new((x / 2f + 0.5f) * width, (0.5f - y / 2f) * height);
    }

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
