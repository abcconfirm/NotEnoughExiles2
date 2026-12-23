using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Navigation;
using Dot = NotEnoughExiles2.Core.Game.Poe2Live.EntityDot;

internal static class MonsterRingsTests
{
    private static Dot Monster(uint id, Poe2Live.Rarity rarity, int hp = 100, byte reaction = 0) =>
        new(id, (nint)id, default, default, Poe2Live.EntityCategory.Monster, "Metadata/Monsters/Test",
            hp, 100, false, reaction, rarity, false);

    public static void Run(Action<bool, string> check)
    {
        var all = new[]
        {
            Monster(1, Poe2Live.Rarity.Normal), Monster(2, Poe2Live.Rarity.Magic),
            Monster(3, Poe2Live.Rarity.Rare), Monster(4, Poe2Live.Rarity.Unique),
        };
        var settings = new RadarSettings();
        check(MonsterRings.Select(all, settings, _ => false).Count == 0, "Monster rings are off by default");

        settings.MonsterRingRare = true;
        var rareOnly = MonsterRings.Select(all, settings, _ => false);
        check(rareOnly.Count == 1 && rareOnly[0].Rarity == Poe2Live.Rarity.Rare, "Only enabled rarities get a ring");

        settings.MonsterRingNormal = true;
        settings.MonsterRingMagic = true;
        settings.MonsterRingUnique = true;
        var dead = new[] { Monster(10, Poe2Live.Rarity.Normal, hp: 0) };
        var friendly = new[] { Monster(11, Poe2Live.Rarity.Normal, reaction: 1) };
        check(MonsterRings.Select(dead, settings, _ => false).Count == 0 &&
            MonsterRings.Select(friendly, settings, _ => false).Count == 0,
            "Dead or friendly monsters get no ring");

        var many = Enumerable.Range(0, 200)
            .Select(i => Monster((uint)(i + 1), (Poe2Live.Rarity)(i % 4))).ToArray();
        var limited = MonsterRings.Select(many, settings, _ => false);
        check(limited.Count == MonsterRings.MaxCount && limited[0].Rarity == Poe2Live.Rarity.Unique &&
            limited[49].Rarity == Poe2Live.Rarity.Unique && limited[50].Rarity == Poe2Live.Rarity.Rare,
            "Rings cap at 150 with Unique first, then Rare");

        check(RadarSettings.ClampMonsterRingRadius(float.NaN) == 60f &&
            RadarSettings.ClampMonsterRingRadius(5f) == 20f &&
            RadarSettings.ClampMonsterRingRadius(999f) == 200f, "Ring radius clamps and rejects NaN");
    }
}
