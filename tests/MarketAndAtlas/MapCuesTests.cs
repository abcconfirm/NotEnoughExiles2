#nullable enable
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Navigation;
using Dot = NotEnoughExiles2.Core.Game.Poe2Live.EntityDot;
using Vector2 = System.Numerics.Vector2;
using Vector3 = NotEnoughExiles2.Core.Game.Vector3;

internal static class MapCuesTests
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private static Dot Boss(uint id, int hp, float x = 0, byte reaction = 0) => new(id, 0, new Vector2(x, 0), default,
        Poe2Live.EntityCategory.Monster, "Metadata/Monsters/Test", hp, 100, false, reaction, Poe2Live.Rarity.Unique, false);

    private static Dot Item(uint id, string name) => new(id, 0, default, default, Poe2Live.EntityCategory.Other,
        "Metadata/MiscellaneousObjects/WorldItem", 0, 0, false, 0, Poe2Live.Rarity.Normal, false, ItemName: name);

    private static (string, double)? Value(Dot e) => e.ItemName == "Divine Orb" ? ("Divine Orb", 300) : (e.ItemName!, 1);

    public static void Run()
    {
        var on = new GuidanceSettings { Enabled = true };
        var cues = new MapCues();
        GuidancePrompt? Tick(long now, bool hidden, params Dot[] dots) => cues.Update(1, now, on, hidden, dots, Value);

        Check(Tick(0, false, Boss(1, 0)) is null && Tick(9000, false, Boss(1, 0)) is null, "A corpse found dead gives no cue");
        Tick(10000, false, Boss(2, 50));
        Tick(10100, false, Boss(2, 0));
        Check(Tick(11000, false, Boss(2, 100)) is null && Tick(12000, false, Boss(2, 100)) is null, "A phase change is not a death");
        Tick(13000, false, Boss(2, 0));
        Check(Tick(14500, false, Boss(2, 0)) is { Kind: GuidancePromptKind.Boss }, "A boss that stays dead gives a cue");
        Check(Tick(18500, false, Boss(2, 0)) is null && Tick(30000, false, Boss(2, 0)) is null, "The cue expires and never repeats");

        Tick(40000, false, Boss(3, 50), Boss(4, 50), Boss(5, 100));
        Tick(41000, false, Boss(3, 0), Boss(4, 50), Boss(5, 100));
        Check(Tick(43000, false, Boss(3, 0), Boss(4, 50), Boss(5, 100)) is null, "The first of two fighting bosses is no cue");
        Tick(44000, false, Boss(4, 0), Boss(5, 100));
        Check(Tick(46000, false, Boss(4, 0), Boss(5, 100)) is { Kind: GuidancePromptKind.Boss }, "An untouched statue does not block the last death");
        Tick(50000, false, Boss(7, 50));
        Tick(50100, false, Boss(7, 0));
        Check(Tick(51700, false) is { Kind: GuidancePromptKind.Boss }, "A body that disappears still counts");
        Tick(60000, false, Boss(6, 50, reaction: 1));
        Tick(61000, false, Boss(6, 0, reaction: 1));
        Check(Tick(63000, false, Boss(6, 0, reaction: 1)) is null, "Friendly uniques are ignored");

        Check(Tick(70000, false, Item(20, "Scroll")) is null, "Cheap drops are ignored");
        Check(Tick(70100, true, Item(21, "Divine Orb")) is null, "Open panels hide cues");
        Check(Tick(70200, false, Item(21, "Divine Orb")) is { Kind: GuidancePromptKind.Loot, Text: "Valuable drop · Divine Orb" },
            "A drop seen behind a panel is announced afterwards");
        Check(Tick(80000, false, Item(21, "Divine Orb")) is null, "Each drop is announced once");
        Check(cues.Update(1, 90000, new GuidanceSettings(), false, [Item(22, "Divine Orb")], Value) is null, "The master switch silences cues");

        Check(MapCues.Spoken(new(GuidancePromptKind.Loot, "Valuable drop · Divine Orb", 0)) == "Valuable drop. Divine Orb", "Spoken drop");
        Check(VoiceCues.Markup("A & <B>", 150) == "<volume level=\"100\"><lang langid=\"409\">A &amp; &lt;B&gt;</lang></volume>", "Voice markup is escaped");
        MapDone();
        Spirits();
        Range();
        Projection();
    }

    private static GuidedPlay.RitualMarker Altar(uint id, float x, bool done) => new(id, new Vector2(x, 0), done);

    private static void MapDone()
    {
        var on = new GuidanceSettings { Enabled = true };
        Vector2[] room = [new(0, 0)];
        MapCues cues = new();
        long now = 0;
        uint area = 1;
        GuidancePromptKind? Tick(GuidedPlay.RitualMarker[] altars, Dot[] dots, bool hidden = false, GuidanceSettings? settings = null) =>
            cues.Update(area, now += 2000, settings ?? on, hidden, dots, static _ => null, altars, room)?.Kind;
        void KillBoss(GuidedPlay.RitualMarker[] altars, float x = 0)
        {
            Tick(altars, [Boss(1, 50, x)]);
            Tick(altars, [Boss(1, 0, x)]);
        }
        const GuidancePromptKind done = GuidancePromptKind.MapDone;

        KillBoss([Altar(1, 300, false), Altar(2, 500, false)]);
        Check(Tick([Altar(1, 300, false), Altar(2, 500, false)], []) == GuidancePromptKind.Boss, "Open altars leave the boss cue alone");
        Tick([], []); Tick([], []);
        Check(Tick([Altar(1, 300, true)], []) is null, "An altar out of sight still counts as open");
        Check(Tick([Altar(2, 500, false), Altar(3, 500, true)], []) == done, "Boss first, then the last altar");
        area = 9; Tick([], []); area = 1;
        for (var i = 0; i < 4; i++)
            Check(Tick([Altar(2, 500, true)], [Boss(1, 0)], hidden: i == 1) is null, "No repeat after a panel or a portal trip");
        Tick([Altar(4, 700, false)], []);
        Check(Tick([Altar(4, 700, true)], []) == done, "An altar found later completes the map again");

        cues = new(); area = 2;
        Tick([Altar(1, 300, false)], []);
        Tick([Altar(1, 300, true)], []);
        KillBoss([]);
        Check(Tick([], []) == done, "Altars first, then one combined cue for the boss");

        cues = new(); area = 3;
        KillBoss([]); Tick([], []);
        area = 9; Tick([], []); area = 3;
        Tick([Altar(1, 300, false)], []);
        Check(Tick([Altar(1, 300, true)], [], hidden: true) is null && Tick([Altar(1, 300, true)], []) == done,
            "The boss is remembered through a portal and a cue behind a panel waits");

        cues = new(); area = 4;
        KillBoss([]);
        Check(Tick([], []) == GuidancePromptKind.Boss, "Without altars only the boss cue shows");
        cues = new();
        Tick([Altar(1, 300, false)], []);
        Check(Tick([Altar(1, 300, true)], []) is null, "Without a boss kill the map is not done");
        KillBoss([], x: 400);
        Check(Tick([], []) == GuidancePromptKind.Boss, "A unique outside the boss room is not the map boss");

        cues = new(); area = 5;
        Check(Tick([Altar(1, 300, true)], [Boss(1, 0)]) is null && Tick([Altar(1, 300, true)], [Boss(1, 0)]) is null,
            "Restarting in a finished map gives no cue");
        cues = new(); area = 6;
        KillBoss([]); Tick([], []); Tick([], []); Tick([], []); Tick([], []);
        Check(Tick([Altar(1, 300, true)], []) is null, "Walking past an altar finished earlier gives no cue");

        cues = new(); area = 8;
        GuidedPlay guided = new();
        GuidancePrompt? Guided(long at, bool complete) =>
            guided.Update(8, at, on, false, default, [Altar(1, 300, complete)], [], null, null);
        KillBoss([Altar(1, 300, false)]); Tick([Altar(1, 300, false)], []); Tick([], []);
        Guided(now, false);
        GuidancePrompt? both = cues.Update(8, now += 100, on, false, [], static _ => null, [Altar(1, 300, true)], room);
        Check(Guided(now, true) is { Kind: GuidancePromptKind.Completion } ritual && MapCues.Replaces(both) &&
            both!.ExpiresAtMs > ritual.ExpiresAtMs, "The last altar gives one combined message that outlasts its own prompt");
        Check(!MapCues.Replaces(null) && !MapCues.Replaces(new(GuidancePromptKind.Boss, "", 0)), "Other cues keep the Ritual prompt");

        cues = new(); area = 7;
        var off = on with { MapDone = false };
        Tick([Altar(1, 300, false)], [], settings: off); Tick([Altar(1, 300, true)], [], settings: off);
        Tick([], [Boss(1, 50)], settings: off); Tick([], [Boss(1, 0)], settings: off);
        Check(Tick([], [], settings: off) == GuidancePromptKind.Boss, "Its own switch turns the cue off");
        Check(MapCues.Spoken(new(done, MapCues.MapDoneText, 0)) == "Map done. Boss and all known altars finished.", "Spoken map done");
    }

    private static Dot Wisp(uint id, float x) => new(id, 0, new Vector2(x, 0), default, Poe2Live.EntityCategory.Monster,
        "Metadata/Monsters/LeagueRitual/RitualWispDaemon", 0, 0, false, 0, Poe2Live.Rarity.Normal, false);

    private static void Range()
    {
        var on = new GuidanceSettings { Enabled = true };   // 3 m = 30 grid
        Check(RitualRange.IsWisp("Metadata/Monsters/LeagueRitual/RitualWispDaemon@80") &&
            !RitualRange.IsWisp("Metadata/Monsters/LeagueRitual/RitualRuneMonster"), "Only wisps carry the range");
        RitualRange range = new();
        long now = 0;
        bool At(float x, Dot[] wisps, bool hidden = false, GuidedPlay.RitualMarker[]? altars = null, GuidanceSettings? settings = null) =>
            range.Update(1, now += 500, settings ?? on, hidden, new Vector2(x, 0), wisps, altars ?? []) is { Kind: GuidancePromptKind.Range };
        void Fresh() { range = new(); now += 60000; }
        bool Leaves(Dot[] wisps, GuidedPlay.RitualMarker[]? altars = null, GuidanceSettings? settings = null)
        {
            At(0, wisps, altars: altars, settings: settings);
            At(50, wisps, altars: altars, settings: settings);
            return At(50, wisps, altars: altars, settings: settings);
        }
        Dot[] one = [Wisp(1, 0)];

        Check(!At(50, one) && !At(50, one), "Starting outside is not leaving");
        Check(!At(0, one) && !At(34, one) && !At(34, one) && !At(34, one), "The edge margin does not warn");
        Check(!At(36, one) && !At(20, one) && !At(36, one), "A short step outside does not warn");
        Check(At(36, one), "Staying outside warns");
        for (var i = 0; i < 4; i++) At(50, one);
        Check(!At(50, one), "The warning ends and does not repeat while outside");
        Check(!Leaves(one), "The cooldown silences a quick second exit");
        now += RitualRange.CooldownMs;
        Check(!At(50, one), "A silenced exit is not announced later");
        Check(Leaves(one), "Leaving again after the cooldown warns");
        Check(!At(0, one), "Going back in removes the warning");

        Fresh();
        Dot[] two = [Wisp(1, 0), Wisp(2, 50)];
        Check(!At(0, two) && !At(50, two) && !At(50, two), "Moving from one wisp to another stays inside");
        Check(!At(100, two) && At(100, two), "Leaving every wisp warns");
        Fresh();
        Check(!At(0, two) && !At(0, [two[1]]) && !At(-20, [two[1]]) && !At(-20, [two[1]]), "A wisp that ends is not the player leaving");
        Fresh();
        Check(!At(0, one) && !At(50, one, hidden: true) && !At(50, one) && !At(50, one), "A panel starts over");
        Fresh();
        Check(!Leaves(one, altars: [Altar(1, 10, true), Altar(2, 10, false)]), "A completed Ritual never warns");
        Fresh();
        Check(Leaves(one, altars: [Altar(1, 100, true), Altar(2, 10, false)]), "Another completed altar does not silence this one");
        Fresh();
        Check(!Leaves(one, settings: on with { RitualRange = false }) && !Leaves(one, settings: new()), "Both switches silence the warning");
        Check(!Leaves(one, settings: on with { RitualRangeMetres = 6 }), "The radius setting applies");
    }

    /// <summary>Positions follow a run recorded on 2026-12-23.</summary>
    private static void Spirits()
    {
        var on = new GuidanceSettings { Enabled = true };
        SpiritGuide guide = new();
        long now = 0;
        Dot Spirit(uint id, float x, float y, int hp = 100) => new(id, 0, new Vector2(x, y), default, Poe2Live.EntityCategory.Monster,
            "Metadata/Monsters/LeagueAzmeri/GuidingLight/GuidingLightDaemonMaze_@79", hp, 100, false, 0, Poe2Live.Rarity.Normal, false);
        bool At(float x, float y, Dot[] dots, bool hidden = false, GuidanceSettings? settings = null, uint area = 1) =>
            guide.Update(area, now += 500, settings ?? on, hidden, new Vector2(x, y), dots) is { Kind: GuidancePromptKind.Spirit };

        Check(!SpiritGuide.IsSpirit("Metadata/Monsters/LeagueAzmeri/GuidingLight/GuidingLightDaemon"), "Only the maze spirits lead");
        var waiting = Spirit(854, 782.5f, 540.5f);
        Check(!At(702, 661, [Spirit(858, 667.5f, 632.5f), waiting]) && !At(687, 653, [Spirit(858, 668.3f, 633.3f), waiting]), "Waiting spirits stay silent");
        Check(At(678, 644, [Spirit(858, 673.5f, 642.5f), waiting]), "A spirit that sets off is announced");
        now += SpiritGuide.DurationMs;
        Check(!At(682, 667, [Spirit(858, 701.8f, 662.6f), waiting]), "Each spirit is announced once");
        Check(!At(786, 548, [Spirit(854, 800.3f, 540.5f)], hidden: true) && At(805, 548, [Spirit(854, 814.7f, 540.5f)]), "A panel delays the next spirit");
        Check(!At(0, 0, [waiting], area: 2) && !At(0, 0, [Spirit(854, 800, 540)], area: 2), "A distant spirit leads someone else");
        Check(!At(790, 540, [Spirit(854, 805, 540)], settings: on with { SpiritGuide = false }, area: 2) &&
            !At(790, 540, [Spirit(854, 805, 540)], settings: new(), area: 2) &&
            !At(790, 540, [Spirit(854, 805, 540, hp: 0)], area: 2), "Both switches and a dead spirit are silent");

        guide = new();
        Dot At2(uint id, nint address, float x, string path) => new(id, address, new Vector2(x, 0), new Vector3 { X = x }, Poe2Live.EntityCategory.Monster,
            path, 100, 100, false, 0, Poe2Live.Rarity.Normal, false);
        var spirit = "Metadata/Monsters/LeagueAzmeri/GuidingLight/GuidingLightDaemonMaze_@79";
        Dot[] Scene(float moved) => [At2(1, 1, 300 + moved, spirit), At2(2, 2, 40, spirit), At2(3, 0, 5, spirit),
            At2(4, 4, 200, "Metadata/" + SpiritGuide.PortalMetadata), At2(5, 5, 10, "Metadata/Monsters/Test")];
        guide.Update(1, 0, on, false, default, Scene(0));
        var marks = guide.Marks(Scene(0)).ConvertAll(m => m.Mark);
        Check(marks.Count == 3 && !marks.Any(m => m.Active) && SpiritGuide.Next(marks, default) is { Portal: true, Label: "Boss portal" },
            "Only loaded spirits and the portal are marked, and the portal beats waiting spirits");
        Check(SpiritGuide.Next(marks.FindAll(m => !m.Portal), default) is { World.X: 40 }, "Otherwise the nearest waiting spirit is next");
        marks = guide.Marks(Scene(20)).ConvertAll(m => m.Mark);
        Check(SpiritGuide.Next(marks, default) is { Active: true, World.X: 320 } && SpiritGuide.Next([], default) is null, "The leading spirit comes first");
        float[] camera = [1, 0, 0, 0, 0, 1, 0, 1, 0, 0, 1, 0, 0, 0, 0, 10];   // w = y + 10
        var ahead = SpiritGuide.Project(new Vector3 { X = 5 }, camera, 1000, 800, out var front);
        Check(front && ahead == new Vector2(750, 400), "A point in front projects normally");
        var behind = SpiritGuide.Project(new Vector3 { X = 5, Y = -20 }, camera, 1000, 800, out front);
        Check(!front && behind.X > 500 && behind.Y > 400, "A point behind the camera keeps its direction");
        Check(MapCues.Spoken(new(GuidancePromptKind.Spirit, SpiritGuide.Text, 0)) == "Follow the blue spirit", "Spoken spirit");
    }

    private static void Projection()
    {
        static Vector3 World(float x, float y, float z = 0) => new() { X = x, Y = y, Z = z };
        List<(Vector2 From, Vector2 To)> segments = [];
        void Project(Vector3 centre, float radius, params float[] m)
        {
            segments.Clear();
            RitualRange.Project(centre, radius, m, 1000, 800, segments);
        }

        // Flat view: 1 world unit = 1 pixel around the screen centre.
        float[] flat = [2 / 1000f, 0, 0, 0, 0, 2 / 800f, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1];
        Project(World(0, 0), 100, flat);
        Check(segments.Count == 64 && segments[0].From == segments[^1].To &&
            segments.All(s => Math.Abs(Vector2.Distance(s.From, new(500, 400)) - 100) < 0.1f), "A visible circle is closed and keeps its radius");
        Project(World(5000, 0), 100, flat);
        Check(segments.Count == 0, "A far circle draws nothing");
        Project(World(0, 0), 100, [.. flat[..15], -1]);
        Check(segments.Count == 0, "Points behind the camera are dropped");
        Project(World(float.NaN, 0), 100, flat);
        Check(segments.Count == 0, "Bad positions draw nothing");

        // Perspective along Y with the camera at Y = 0 inside the circle.
        Project(World(0, 50), 100, 1, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 100, 0, 0);
        Check(segments.Count is > 0 and < 64 && segments.All(s => Vector2.Distance(s.From, s.To) <= 200),
            "A circle through the camera plane never draws long lines");

        var frame = RitualRangeFrame.Create([World(0, 0, 9), World(1000, 0, 9)], World(990, 0, 4), 3);
        Check(frame is { Inside: true, Centres.Count: 2 } && frame.Centres.All(c => c.Z == 4), "Inside any wisp counts, on the player's ground");
        Check(RitualRangeFrame.Create([World(0, 0)], World(330, 0), 3) is { Inside: false } &&
            RitualRangeFrame.Create([World(0, 0)], World(320, 0), 3) is { Inside: true }, "3 m are 326 world units");
        Check(RitualRangeFrame.Create([], World(0, 0), 3) is null, "No wisp, no circle");
    }
}
