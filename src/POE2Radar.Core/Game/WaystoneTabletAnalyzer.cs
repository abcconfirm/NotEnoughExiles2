using System.Text;

namespace POE2Radar.Core.Game;

/// <summary>How a waystone/tablet affix is classified against the bundled RePoE mod/stat tables.</summary>
public enum WaystoneFlagDirection
{
    Reward,
    Danger,
    PositiveReward, // value >= 0 is a reward; a negative roll is a danger
    PositiveDanger, // value >= 0 is a danger; a negative roll is a reward
}

/// <summary>One documented mod-family flag rule. Rules are matched by ID prefix in declaration order.</summary>
public sealed record WaystoneFlagRule(
    string Prefix,
    WaystoneFlagDirection Direction,
    string? RewardFlag,
    string? DangerFlag,
    string Note = "");

/// <summary>An affix as supplied to the offline analyzer (kind, internal mod id and rolled values).</summary>
public readonly record struct WaystoneInputMod(string Kind, string Id, IReadOnlyList<int> Values);

/// <summary>One analyzed implicit/explicit affix with both translated and raw fallback data.</summary>
public sealed record WaystoneAnalyzedMod(
    string Kind,
    string Id,
    IReadOnlyList<int> Values,
    IReadOnlyList<string> Lines,
    IReadOnlyList<string> Flags,
    bool IsDanger,
    bool IsReward,
    bool IsFallback,
    bool IsUnknown,
    string RawText);

/// <summary>Offline waystone / Precursor Tablet card data. Unknown values remain null.</summary>
public sealed record WaystoneTabletAnalysis(
    string Kind,
    string RawName,
    string BaseName,
    string Metadata,
    int? Tier,
    int? AreaLevel,
    string? TabletType,
    int? Uses,
    int? ItemLevel,
    bool Identified,
    IReadOnlyList<WaystoneAnalyzedMod> Mods,
    IReadOnlyList<string> DangerFlags,
    IReadOnlyList<string> RewardFlags,
    int DangerMods,
    int RewardMods,
    int UnknownMods,
    int Score,
    string KeepHint,
    string SearchText);

/// <summary>
/// Pure, offline analyzer for Waystones (Tier 1-16) and Precursor Tablets. Identification is based on the
/// exact English/base-type names present in the bundled i18n and pricing data (including zh-TW aliases);
/// metadata is reported for later live validation but is not guessed into a classification. All mods are
/// translated through <see cref="ItemModTranslator"/> with raw id+values fallback, and only mod families in
/// <see cref="FlagRules"/> receive danger/reward flags.
/// </summary>
public static class WaystoneTabletAnalyzer
{
    public const string UnknownKind = "Unknown";
    public const string WaystoneKind = "Waystone";
    public const string TabletKind = "Tablet";

    private static readonly string[] KnownTabletTypes =
    {
        "Expedition", "Abyss", "Temple", "Ritual", "Overseer", "Breach", "Delirium", "Irradiated",
    };

    // Documented in docs/poe2-1.0-recovery.md. First matching prefix wins; roll direction is only
    // interpreted for the four Positive* families where the embedded table has min/max roll branches.
    public static IReadOnlyList<WaystoneFlagRule> FlagRules { get; } = new[]
    {
        new WaystoneFlagRule("MapMonsterAdditionalPacks", WaystoneFlagDirection.Reward, "ExtraPacks", null, "extra monster packs"),
        new WaystoneFlagRule("MapAdditional", WaystoneFlagDirection.Reward, "ExtraContent", null, "additional strongbox/essence/exile/spirit"),
        new WaystoneFlagRule("MapAreaContains", WaystoneFlagDirection.Reward, "ExtraContent", null, "area contains league content"),
        new WaystoneFlagRule("MapExpedition", WaystoneFlagDirection.Reward, "Expedition", null, "Expedition content"),
        new WaystoneFlagRule("MapAbyssalOverrun", WaystoneFlagDirection.Reward, "Abyss", "AbyssDanger", "Abyssal overrun"),
        new WaystoneFlagRule("MapAbyssRareMonstersAbyssalModifier", WaystoneFlagDirection.Reward, "Abyss", "MonsterToughness", "Abyss rare modifiers"),
        new WaystoneFlagRule("MapAbyssDamageRotation", WaystoneFlagDirection.Danger, null, "PlayerPenalty", "periodic no-damage window"),
        new WaystoneFlagRule("MapAbyssMarkedForDeath", WaystoneFlagDirection.Danger, null, "PlayerPenalty", "Marked for Death"),
        new WaystoneFlagRule("MapAbyssModManaSiphonGround", WaystoneFlagDirection.Danger, null, "GroundHazard", "Mana Siphoning Ground"),
        new WaystoneFlagRule("MapAbyssVines", WaystoneFlagDirection.Danger, null, "PlayerPenalty", "Grasping Vines"),
        new WaystoneFlagRule("MapAbyssRareMonstersSoulEater", WaystoneFlagDirection.Danger, null, "MonsterToughness", "Soul Eater rares"),
        new WaystoneFlagRule("MapAbyss", WaystoneFlagDirection.Reward, "Abyss", null, "Abyss content/rewards"),
        new WaystoneFlagRule("MapSpread", WaystoneFlagDirection.Danger, null, "GroundHazard", "burning/chilled/shocked ground"),
        new WaystoneFlagRule("MapPlayerEnfeeble", WaystoneFlagDirection.Danger, null, "Curse", "periodic Enfeeble"),
        new WaystoneFlagRule("MapPlayerTemporalChains", WaystoneFlagDirection.Danger, null, "Curse", "periodic Temporal Chains"),
        new WaystoneFlagRule("MapPlayerElementalWeakness", WaystoneFlagDirection.Danger, null, "Curse", "periodic Elemental Weakness"),
        new WaystoneFlagRule("MapPlayerRecoveryRate", WaystoneFlagDirection.PositiveReward, "PlayerRecovery", "PlayerPenalty", "more/less Life+ES recovery"),
        new WaystoneFlagRule("MapPlayerFlaskChargeGain", WaystoneFlagDirection.PositiveReward, "FlaskCharges", "PlayerPenalty", "increased/reduced flask charges"),
        new WaystoneFlagRule("MapPlayerCooldownRecovery", WaystoneFlagDirection.PositiveReward, "CooldownRecovery", "PlayerPenalty", "more/less cooldown recovery"),
        new WaystoneFlagRule("MapPlayerMaximumResists", WaystoneFlagDirection.PositiveReward, "MaxResist", "PlayerPenalty", "maximum player resistances"),
        new WaystoneFlagRule("MapMonstersCurseEffectOnSelf", WaystoneFlagDirection.PositiveReward, "CurseEffect", "PlayerPenalty", "more/less curse effect on monsters"),
        new WaystoneFlagRule("MapMonstersBaseSelfCriticalMultiplier", WaystoneFlagDirection.PositiveDanger, "CritVulnerability", "MonsterToughness", "reduced/increased extra crit damage taken by monsters"),
        new WaystoneFlagRule("MapMonsterLifeIncrease", WaystoneFlagDirection.PositiveDanger, "MonsterVulnerability", "MonsterLife", "more/less monster life"),
        new WaystoneFlagRule("MapMonsterDamageAs", WaystoneFlagDirection.Danger, null, "MonsterDamage", "extra elemental/chaos damage"),
        new WaystoneFlagRule("MapMonsterDamageIncrease", WaystoneFlagDirection.Danger, null, "MonsterDamage", "increased monster damage"),
        new WaystoneFlagRule("MapMonstersElementalPenetration", WaystoneFlagDirection.Danger, null, "MonsterPenetration", "elemental penetration"),
        new WaystoneFlagRule("MapMonsterCritIncrease", WaystoneFlagDirection.Danger, null, "MonsterCrit", "monster critical hits"),
        new WaystoneFlagRule("MapMonsterSpeedIncrease", WaystoneFlagDirection.Danger, null, "MonsterSpeed", "monster attack/cast/move speed"),
        new WaystoneFlagRule("MapMonsterAdditionalProjectiles", WaystoneFlagDirection.Danger, null, "MonsterProjectiles", "additional projectiles"),
        new WaystoneFlagRule("MapMonsterIncreasedAreaOfEffect", WaystoneFlagDirection.Danger, null, "MonsterArea", "monster area of effect"),
        new WaystoneFlagRule("MapMonsterPoisoning", WaystoneFlagDirection.Danger, null, "MonsterAilments", "poison on hit"),
        new WaystoneFlagRule("MapMonsterBleeding", WaystoneFlagDirection.Danger, null, "MonsterAilments", "bleeding on hit"),
        new WaystoneFlagRule("MapMonsterElementAilmentChance", WaystoneFlagDirection.Danger, null, "MonsterAilments", "elemental ailment application"),
        new WaystoneFlagRule("MapMonsterStunBuildup", WaystoneFlagDirection.Danger, null, "MonsterStun", "increased stun buildup"),
        new WaystoneFlagRule("MapMonsterArmourBreak", WaystoneFlagDirection.Danger, null, "MonsterArmourBreak", "monster armour break"),
        new WaystoneFlagRule("MapMonsterAccuracy", WaystoneFlagDirection.Danger, null, "MonsterAccuracy", "increased accuracy"),
        new WaystoneFlagRule("MapMonsterElementalResistances", WaystoneFlagDirection.Danger, null, "MonsterToughness", "monster elemental resistances"),
        new WaystoneFlagRule("MapMonsterArmoured", WaystoneFlagDirection.Danger, null, "MonsterToughness", "armoured monsters"),
        new WaystoneFlagRule("MapMonsterEvasive", WaystoneFlagDirection.Danger, null, "MonsterToughness", "evasive monsters"),
        new WaystoneFlagRule("MapMonsterEnergyShield", WaystoneFlagDirection.Danger, null, "MonsterToughness", "extra monster energy shield"),
        new WaystoneFlagRule("MapMonsterStunAilmentThreshold", WaystoneFlagDirection.Danger, null, "MonsterToughness", "stun/ailment threshold"),
        new WaystoneFlagRule("MapMonstersStealCharges", WaystoneFlagDirection.Danger, null, "MonsterCharges", "monsters steal charges"),
        new WaystoneFlagRule("MapMonster", WaystoneFlagDirection.Danger, null, "MonsterDanger", "other MapMonster* waystone danger mod"),
        new WaystoneFlagRule("qweMapModsForPOE2StartHere", WaystoneFlagDirection.Danger, null, "MonsterDamage", "RePoE sample waystone mod"),
        new WaystoneFlagRule("TowerAddMapBosses", WaystoneFlagDirection.Reward, "TabletMechanic", "EmpoweredBoss", "Empowers the map boss"),
        new WaystoneFlagRule("TowerAdd", WaystoneFlagDirection.Reward, "TabletMechanic", null, "tablet implicit mechanic"),
        new WaystoneFlagRule("TowerMonsterEffectiveness", WaystoneFlagDirection.Danger, null, "MonsterEffectiveness", "monster effectiveness"),
        new WaystoneFlagRule("TowerRareAdditionalModChance", WaystoneFlagDirection.Danger, null, "ExtraRareMods", "rare monsters gain additional modifiers"),
        new WaystoneFlagRule("TowerMapAdditionalModifier", WaystoneFlagDirection.Danger, null, "ExtraMapMods", "extra random map modifiers"),
        new WaystoneFlagRule("TowerMapAdditionalUniqueMonsterModifier", WaystoneFlagDirection.Danger, null, "ExtraBossMods", "extra unique-monster modifiers"),
        new WaystoneFlagRule("TowerBreachRareMonsterIncrease", WaystoneFlagDirection.Reward, "Breach", "RareMonsters", "additional rare breach monsters"),
        new WaystoneFlagRule("TowerBreachAdditionalRares", WaystoneFlagDirection.Reward, "Breach", "RareMonsters", "additional rare breach monsters"),
        new WaystoneFlagRule("TowerBreachRareMonsterPotency", WaystoneFlagDirection.Danger, null, "MonsterToughness", "breach rare potency"),
        new WaystoneFlagRule("TowerExpeditionRareMonsters", WaystoneFlagDirection.Reward, "Expedition", "RareMonsters", "more rare expedition monsters"),
        new WaystoneFlagRule("TowerDeliriumDifficultyIncrease", WaystoneFlagDirection.Danger, null, "DeliriumDifficulty", "delirium scales faster"),
        new WaystoneFlagRule("TowerRitualRareMonsters", WaystoneFlagDirection.Reward, "Ritual", "RareMonsters", "more rare ritual monsters"),
        new WaystoneFlagRule("TowerRitualMagicMonsters", WaystoneFlagDirection.Reward, "Ritual", "MagicMonsters", "more magic ritual monsters"),
        new WaystoneFlagRule("TowerRitualRerollCostIncrease", WaystoneFlagDirection.Danger, null, "RitualCost", "higher reroll tribute cost"),
        new WaystoneFlagRule("TowerRitualDeferCostIncrease", WaystoneFlagDirection.Danger, null, "RitualCost", "higher defer tribute cost"),
        new WaystoneFlagRule("TowerAbyssMonsterIncrease", WaystoneFlagDirection.Reward, "Abyss", "MonsterDensity", "more abyss monsters"),
        new WaystoneFlagRule("TowerAbyssRareMonsterIncrease", WaystoneFlagDirection.Reward, "Abyss", "RareMonsters", "additional rare abyss monsters"),
        new WaystoneFlagRule("TowerAbyssEnhancedMonstersPerChasm", WaystoneFlagDirection.Reward, "Abyss", "Difficulty", "difficulty/reward per closed pit"),
        new WaystoneFlagRule("TowerAbyssExtraModifiers", WaystoneFlagDirection.Danger, null, "ExtraMods", "abyssal monster modifiers"),
        new WaystoneFlagRule("TowerDroppedItemQuantityIncrease", WaystoneFlagDirection.Reward, "ItemQuantity", null, "increased item quantity"),
        new WaystoneFlagRule("TowerDroppedItemRarityIncrease", WaystoneFlagDirection.Reward, "ItemRarity", null, "increased item rarity"),
        new WaystoneFlagRule("TowerDroppedGoldIncrease", WaystoneFlagDirection.Reward, "Gold", null, "increased gold"),
        new WaystoneFlagRule("TowerExperienceGainIncrease", WaystoneFlagDirection.Reward, "Experience", null, "increased experience"),
        new WaystoneFlagRule("TowerPackSizeIncrease", WaystoneFlagDirection.Reward, "PackSize", null, "increased pack size"),
        new WaystoneFlagRule("TowerMagicPackIncrease", WaystoneFlagDirection.Reward, "PackSize", null, "more magic packs"),
        new WaystoneFlagRule("TowerRarePackIncrease", WaystoneFlagDirection.Reward, "PackSize", null, "more rare packs"),
        new WaystoneFlagRule("TowerMonsterRarityIncrease", WaystoneFlagDirection.Reward, "MonsterRarity", null, "more magic/rare packs"),
        new WaystoneFlagRule("TowerRareChestCount", WaystoneFlagDirection.Reward, "RareChests", null, "additional rare chest"),
        new WaystoneFlagRule("TowerMapDroppedMapsIncrease", WaystoneFlagDirection.Reward, "MapDrops", null, "increased map/waystone drops"),
        new WaystoneFlagRule("TowerAdditional", WaystoneFlagDirection.Reward, "ExtraContent", null, "additional league content"),
        new WaystoneFlagRule("TowerStoneCircle", WaystoneFlagDirection.Reward, "ExtraContent", null, "summoning circle"),
        new WaystoneFlagRule("TowerMapBoss", WaystoneFlagDirection.Reward, "MapBoss", null, "map boss rewards"),
        new WaystoneFlagRule("TowerBreach", WaystoneFlagDirection.Reward, "Breach", null, "Breach content/rewards"),
        new WaystoneFlagRule("TowerExpedition", WaystoneFlagDirection.Reward, "Expedition", null, "Expedition content/rewards"),
        new WaystoneFlagRule("TowerDelirium", WaystoneFlagDirection.Reward, "Delirium", null, "Delirium content/rewards"),
        new WaystoneFlagRule("TowerRitual", WaystoneFlagDirection.Reward, "Ritual", null, "Ritual content/rewards"),
        new WaystoneFlagRule("TowerAbyss", WaystoneFlagDirection.Reward, "Abyss", null, "Abyss content/rewards"),
        new WaystoneFlagRule("TowerIncursion", WaystoneFlagDirection.Reward, "Incursion", null, "Vaal beacon/Incursion content"),
        new WaystoneFlagRule("UniqueBiomeTablet", WaystoneFlagDirection.Reward, "UniqueTablet", null, "unique biome tablet"),
        new WaystoneFlagRule("UniqueMapAbyssOverrun", WaystoneFlagDirection.Reward, "Abyss", "AbyssDanger", "Abyssal overrun"),
    };

    private static readonly System.Text.RegularExpressions.Regex WaystoneTierRx =
        new(@"^Waystone\s*\(Tier\s*(\d+)\)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Identify kind/tier/tablet type from the item's displayed base name (English or zh-TW).</summary>
    public static (string Kind, int? Tier, string? TabletType) Identify(string? baseName)
    {
        var english = LocalizedItemNames.ToEnglish((baseName ?? "").Trim());
        if (english.Length == 0) return (UnknownKind, null, null);
        if (string.Equals(english, "Waystone", StringComparison.OrdinalIgnoreCase))
            return (WaystoneKind, null, null);
        var m = WaystoneTierRx.Match(english);
        if (m.Success)
        {
            var tier = int.TryParse(m.Groups[1].Value, out var n) && n is >= 1 and <= 16 ? n : (int?)null;
            return (WaystoneKind, tier, null);
        }
        if (english.EndsWith(" Tablet", StringComparison.OrdinalIgnoreCase) && english.Length > " Tablet".Length)
        {
            var type = english[..^" Tablet".Length].Trim();
            return (TabletKind, null, type.Length > 0 ? type : null);
        }
        return (UnknownKind, null, null);
    }

    /// <summary>True when the base name is one of the eight tablet types named in the bundled i18n table.</summary>
    public static bool IsKnownTabletType(string? type) =>
        !string.IsNullOrWhiteSpace(type) && KnownTabletTypes.Any(t => string.Equals(t, type.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Run the full offline analysis for one item. Unknown item fields remain null/Unknown.</summary>
    public static WaystoneTabletAnalysis Analyze(string? metadata, string? baseName, bool identified, int? itemLevel,
        IReadOnlyList<WaystoneInputMod>? affixes)
    {
        var rawName = (baseName ?? "").Trim();
        var english = LocalizedItemNames.ToEnglish(rawName);
        var (kind, tier, tabletType) = Identify(rawName);
        var mods = new List<WaystoneAnalyzedMod>();
        var dangerFlags = new List<string>();
        var rewardFlags = new List<string>();
        var dangerMods = 0;
        var rewardMods = 0;
        var unknownMods = 0;

        if (affixes != null)
        {
            foreach (var input in affixes)
            {
                if (string.IsNullOrWhiteSpace(input.Id)) continue;
                var values = input.Values?.ToArray() ?? Array.Empty<int>();
                var lines = ItemModTranslator.Shared.RenderMod(input.Id, values);
                if (lines.Count == 0) lines = new List<string> { $"{input.Id} ({string.Join(",", values)})" };
                var statIds = ItemModTranslator.Shared.StatIdsFor(input.Id);
                var fallback = statIds == null || lines.All(IsRawFallback);
                var (isReward, isDanger, rewardFlag, dangerFlag, unknown) = Classify(input.Id, values);
                var flags = new List<string>();
                if (dangerFlag != null) flags.Add("Danger:" + dangerFlag);
                if (rewardFlag != null) flags.Add("Reward:" + rewardFlag);
                if (isDanger)
                {
                    dangerMods++;
                    if (dangerFlag != null && !dangerFlags.Contains(dangerFlag, StringComparer.OrdinalIgnoreCase)) dangerFlags.Add(dangerFlag);
                }
                if (isReward)
                {
                    rewardMods++;
                    if (rewardFlag != null && !rewardFlags.Contains(rewardFlag, StringComparer.OrdinalIgnoreCase)) rewardFlags.Add(rewardFlag);
                }
                if (unknown) unknownMods++;
                mods.Add(new WaystoneAnalyzedMod(
                    NormalizeKind(input.Kind), input.Id, values, lines, flags, isDanger, isReward, fallback, unknown,
                    $"{input.Id} [{string.Join(", ", values)}]"));
            }
        }

        int? uses = null;
        if (kind == TabletKind && affixes != null)
        {
            foreach (var input in affixes)
            {
                if (!string.Equals(NormalizeKind(input.Kind), "Implicit", StringComparison.OrdinalIgnoreCase)) continue;
                if (!input.Id.StartsWith("TowerAdd", StringComparison.Ordinal)) continue;
                if (input.Values is { Count: > 0 } && input.Values[0] > 0)
                    uses = uses is { } current ? Math.Max(current, input.Values[0]) : input.Values[0];
            }
        }

        var score = rewardMods * 2 - dangerMods * 3;
        var keepHint = BuildKeepHint(mods.Count, rewardMods, dangerMods, unknownMods, score);
        var analysis = new WaystoneTabletAnalysis(
            kind, rawName, english, metadata ?? "", tier, null, tabletType, uses, itemLevel, identified,
            mods, dangerFlags, rewardFlags, dangerMods, rewardMods, unknownMods, score, keepHint, "");
        return analysis with { SearchText = BuildStashSearchText(analysis) };
    }

    /// <summary>First matching flag family; unmatched mod ids remain explicitly unknown (no guessed flags).</summary>
    public static (bool IsReward, bool IsDanger, string? RewardFlag, string? DangerFlag, bool Unknown)
        Classify(string modId, IReadOnlyList<int> values)
    {
        foreach (var rule in FlagRules)
        {
            if (!modId.StartsWith(rule.Prefix, StringComparison.Ordinal)) continue;
            if (rule.Direction is WaystoneFlagDirection.PositiveReward or WaystoneFlagDirection.PositiveDanger &&
                values.Count == 0)
                return (false, false, null, null, true); // no roll -> direction unknown, never guessed
            return rule.Direction switch
            {
                WaystoneFlagDirection.Reward or WaystoneFlagDirection.Danger =>
                    (rule.RewardFlag != null, rule.DangerFlag != null, rule.RewardFlag, rule.DangerFlag, false),
                WaystoneFlagDirection.PositiveReward => values[0] < 0
                    ? (false, rule.DangerFlag != null, null, rule.DangerFlag, rule.DangerFlag == null)
                    : (rule.RewardFlag != null, false, rule.RewardFlag, null, rule.RewardFlag == null),
                WaystoneFlagDirection.PositiveDanger => values[0] < 0
                    ? (rule.RewardFlag != null, false, rule.RewardFlag, null, rule.RewardFlag == null)
                    : (false, rule.DangerFlag != null, null, rule.DangerFlag, rule.DangerFlag == null),
                _ => (false, false, null, null, true),
            };
        }
        return (false, false, null, null, true);
    }

    private static string NormalizeKind(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "implicit" => "Implicit",
        "explicit" => "Explicit",
        "enchant" => "Enchant",
        _ => string.IsNullOrWhiteSpace(kind) ? "Explicit" : kind.Trim(),
    };

    private static bool IsRawFallback(string line)
    {
        line = line.Trim();
        if (line.Length == 0 || !line.EndsWith(')')) return false;
        var idx = line.LastIndexOf(" (", StringComparison.Ordinal);
        if (idx <= 0) return false;
        var rawId = line[..idx];
        if (rawId.Length == 0) return false;
        foreach (var ch in rawId)
            if (!(char.IsLetterOrDigit(ch) || ch is '_' or '%' or '+' or '-' or '.')) return false;
        var values = line[(idx + 2)..^1].Split(',', StringSplitOptions.TrimEntries);
        return values.Length > 0 && values.All(v => int.TryParse(v, out _));
    }

    private static string BuildKeepHint(int modCount, int rewardMods, int dangerMods, int unknownMods, int score)
    {
        if (modCount == 0) return "No mods read";
        if (rewardMods == 0 && dangerMods == 0) return unknownMods > 0 ? "Unrated (unknown mods)" : "No known flags";
        if (dangerMods == 0 && rewardMods > 0) return "Keep candidate";
        if ((dangerMods > 0 && rewardMods == 0) || score <= -3) return "Avoid";
        if (score >= 4 && rewardMods > dangerMods) return "Keep candidate";
        return dangerMods > 0 ? "Use with caution" : "Check rolls";
    }

    /// <summary>Copyable simple stash search text: quoted base name + up to three translated mod lines.</summary>
    public static string BuildStashSearchText(WaystoneTabletAnalysis analysis)
    {
        var terms = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(analysis.BaseName)) terms.Add(QuoteSearch(analysis.BaseName));
        foreach (var mod in analysis.Mods)
        {
            if (mod.IsFallback || mod.IsUnknown) continue;
            if (!mod.Kind.Equals("Implicit", StringComparison.OrdinalIgnoreCase) &&
                !mod.Kind.Equals("Explicit", StringComparison.OrdinalIgnoreCase)) continue;
            var line = mod.Lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l));
            if (line == null) continue;
            var term = CollapseWhitespace(line).Replace('"', '\'');
            if (term.Length == 0) continue;
            terms.Add(QuoteSearch(term));
            if (terms.Count >= 4) break;
        }
        return string.Join(" ", terms);
    }

    private static string QuoteSearch(string value) => "\"" + CollapseWhitespace(value).Replace('"', '\'') + "\"";

    private static string CollapseWhitespace(string value)
    {
        var sb = new StringBuilder(value.Length);
        var space = false;
        foreach (var ch in value.Trim())
        {
            if (char.IsWhiteSpace(ch)) { space = sb.Length > 0; continue; }
            if (space) { sb.Append(' '); space = false; }
            sb.Append(ch);
        }
        return sb.ToString();
    }
}
