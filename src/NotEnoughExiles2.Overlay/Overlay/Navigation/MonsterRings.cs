using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;

namespace NotEnoughExiles2.Overlay.Navigation;

/// <summary>Pure selection rule for monster ground rings: enabled rarities, living hostile monsters,
/// ordered Unique, Rare, Magic, Normal, capped at 150.</summary>
public static class MonsterRings
{
    public const int MaxCount = 150;

    public static IReadOnlyList<Poe2Live.EntityDot> Select(IReadOnlyList<Poe2Live.EntityDot> entities,
        RadarSettings settings, Func<Poe2Live.EntityDot, bool> isHidden)
    {
        if (!settings.MonsterRingUnique && !settings.MonsterRingRare &&
            !settings.MonsterRingMagic && !settings.MonsterRingNormal) return Array.Empty<Poe2Live.EntityDot>();
        var result = new List<Poe2Live.EntityDot>();
        for (var i = (int)Poe2Live.Rarity.Unique; i >= (int)Poe2Live.Rarity.Normal; i--)
        {
            var rarity = (Poe2Live.Rarity)i;
            var on = rarity switch
            {
                Poe2Live.Rarity.Normal => settings.MonsterRingNormal,
                Poe2Live.Rarity.Magic => settings.MonsterRingMagic,
                Poe2Live.Rarity.Rare => settings.MonsterRingRare,
                Poe2Live.Rarity.Unique => settings.MonsterRingUnique,
                _ => false,
            };
            if (!on) continue;
            foreach (var e in entities)
            {
                if (result.Count >= MaxCount) return result;
                if (e.Rarity != rarity || e.Address == 0 || e.Category != Poe2Live.EntityCategory.Monster ||
                    !e.IsAlive || e.IsFriendly || e.HpMax <= 0) continue;
                if (isHidden(e)) continue;
                result.Add(e);
            }
        }
        return result;
    }
}
