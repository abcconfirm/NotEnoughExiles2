#nullable enable
using POE2Radar.Core.Game;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Navigation;
using Dot = POE2Radar.Core.Game.Poe2Live.EntityDot;
using Vector2 = System.Numerics.Vector2;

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
    }
}
