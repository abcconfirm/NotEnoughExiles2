using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Items;

internal static class WaystoneTabletFixtures
{
    public static void Run(Action<bool, string> check)
    {
        // Identification: all 16 waystone tiers, zh-TW alias, unsupported tier stays unknown.
        for (var tier = 1; tier <= 16; tier++)
        {
            var id = WaystoneTabletAnalyzer.Identify($"Waystone (Tier {tier})");
            check(id.Kind == WaystoneTabletAnalyzer.WaystoneKind && id.Tier == tier, $"Waystone tier {tier}");
        }
        var localized = WaystoneTabletAnalyzer.Identify("\u63db\u754c\u77f3\uff08\u968e\u7d1a 10\uff09");
        check(localized.Kind == WaystoneTabletAnalyzer.WaystoneKind && localized.Tier == 10, "zh-TW waystone alias");
        var unsupportedTier = WaystoneTabletAnalyzer.Identify("Waystone (Tier 17)");
        check(unsupportedTier.Kind == WaystoneTabletAnalyzer.WaystoneKind && unsupportedTier.Tier == null,
            "Unsupported waystone tier remains unknown");

        // All tablet types named in the bundled tables, plus generic suffix classification.
        foreach (var type in new[] { "Expedition", "Abyss", "Temple", "Ritual", "Overseer", "Breach", "Delirium", "Irradiated" })
        {
            var id = WaystoneTabletAnalyzer.Identify(type + " Tablet");
            check(id.Kind == WaystoneTabletAnalyzer.TabletKind && id.TabletType == type && WaystoneTabletAnalyzer.IsKnownTabletType(type),
                $"Tablet type {type}");
        }
        var customTablet = WaystoneTabletAnalyzer.Identify("Future Tablet");
        check(customTablet.Kind == WaystoneTabletAnalyzer.TabletKind && customTablet.TabletType == "Future",
            "Unknown tablet type keeps its displayed type");
        check(WaystoneTabletAnalyzer.Identify("Chaos Orb").Kind == WaystoneTabletAnalyzer.UnknownKind, "Non-tablet is unknown");

        // Waystone card: translation, flags, raw fallback, score/hint, unknown fields.
        var waystone = WaystoneTabletAnalyzer.Analyze(
            "Metadata/Items/Map/TestWaystone", "Waystone (Tier 15)", true, 80,
            [
                new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30]),
                new WaystoneInputMod("Explicit", "MapAdditionalStrongbox1", [1]),
                new WaystoneInputMod("Explicit", "MapPlayerRecoveryRate1", [-20]),
                new WaystoneInputMod("Explicit", "MysteryWaystoneMod", [7]),
            ]);
        check(waystone.Kind == WaystoneTabletAnalyzer.WaystoneKind && waystone.Tier == 15 && waystone.AreaLevel == null &&
            waystone.ItemLevel == 80 && waystone.Uses == null && waystone.TabletType == null, "Waystone header fields");
        check(waystone.Mods.Count == 4 && waystone.Mods[0].Lines.Any(l => l.Contains("Monster Damage")),
            "Waystone mods translate with rolls");
        check(waystone.Mods.Any(m => m.Id == "MysteryWaystoneMod" && m.IsFallback && m.IsUnknown &&
            m.RawText == "MysteryWaystoneMod [7]" && m.Lines.Any(l => l.Contains("MysteryWaystoneMod") && l.Contains("7"))),
            "Unknown mod keeps raw id+values fallback");
        check(waystone.DangerFlags.Contains("MonsterDamage") && waystone.DangerFlags.Contains("PlayerPenalty") &&
            waystone.RewardFlags.Contains("ExtraContent") && waystone.DangerMods == 2 && waystone.RewardMods == 1 &&
            waystone.UnknownMods == 1, "Waystone danger/reward flags");
        check(waystone.Score == -4 && waystone.KeepHint == "Avoid", "Waystone score/hint");
        check(waystone.SearchText.StartsWith("\"Waystone (Tier 15)\"", StringComparison.Ordinal) &&
            waystone.SearchText.Contains("\"30% increased Monster Damage\"") &&
            !waystone.SearchText.Contains("MysteryWaystoneMod"), "Waystone search text skips raw fallback");

        // Positive/negative roll direction and tablet uses.
        var tablet = WaystoneTabletAnalyzer.Analyze(
            "Metadata/Items/Tablet/TestBreach", "Breach Tablet", true, 82,
            [
                new WaystoneInputMod("Implicit", "TowerAddBreachToMapsImplicit", [3]),
                new WaystoneInputMod("Explicit", "TowerDroppedItemQuantityIncrease1", [12]),
                new WaystoneInputMod("Explicit", "TowerBreachRareMonsterIncrease", [1]),
            ]);
        check(tablet.Kind == WaystoneTabletAnalyzer.TabletKind && tablet.TabletType == "Breach" && tablet.Uses == 3 &&
            tablet.Tier == null && tablet.AreaLevel == null, "Tablet type and implicit uses");
        check(tablet.Mods[0].Lines.Any(l => l.Contains("Breach") && l.Contains("3 uses remaining")),
            "Tablet implicit translation includes uses");
        check(tablet.Mods[1].IsFallback && !tablet.Mods[1].IsUnknown && tablet.RewardFlags.Contains("ItemQuantity"),
            "Known untranslated stat keeps fallback line and flag");
        check(tablet.RewardFlags.Contains("Breach") && tablet.DangerFlags.Contains("RareMonsters") &&
            tablet.Score == 3 && tablet.KeepHint == "Use with caution", "Tablet reward+danger score");
        check(tablet.SearchText.Contains("\"Breach Tablet\"") && tablet.SearchText.Contains("Breach") &&
            !tablet.SearchText.Contains('\n'), "Tablet search text is single-line");

        var lifeDanger = WaystoneTabletAnalyzer.Classify("MapMonsterLifeIncrease1", [20]);
        var lifeReward = WaystoneTabletAnalyzer.Classify("MapMonsterLifeIncrease1", [-20]);
        check(lifeDanger.IsDanger && lifeDanger.DangerFlag == "MonsterLife" && lifeReward.IsReward &&
            lifeReward.RewardFlag == "MonsterVulnerability", "Roll sign reverses monster-life flag");
        var bosses = WaystoneTabletAnalyzer.Classify("TowerAddMapBossesToMapsImplicit", [2]);
        check(bosses.IsReward && bosses.IsDanger && bosses.RewardFlag == "TabletMechanic" && bosses.DangerFlag == "EmpoweredBoss",
            "Tablet implicit can carry reward and danger flags");
        check(WaystoneTabletAnalyzer.Classify("FutureWaystoneMod", [1]).Unknown, "Unmatched mod flags stay unknown");

        // Only the verified "use(s) remaining" implicit description supplies Uses; arbitrary TowerAdd* ids do not.
        var nonUseTablet = WaystoneTabletAnalyzer.Analyze("meta", "Breach Tablet", true, 82,
        [
            new WaystoneInputMod("Implicit", "TowerAdditionalStrongboxChance", [50]),
            new WaystoneInputMod("Implicit", "TowerAddFutureMechanic", [4]),
            new WaystoneInputMod("Explicit", "TowerAddExplicitTrap", [3]),
        ]);
        check(nonUseTablet.Uses == null && nonUseTablet.RewardFlags.Contains("ExtraContent") &&
            nonUseTablet.Mods.Any(m => m.Id == "TowerAddFutureMechanic" && m.IsFallback &&
                m.RawText == "TowerAddFutureMechanic [4]"),
            "Only verified implicit use-count signal sets Uses, not arbitrary TowerAdd* mods");
        var validAndExtraImplicit = WaystoneTabletAnalyzer.Analyze("meta", "Breach Tablet", true, 82,
        [
            new WaystoneInputMod("Implicit", "TowerAddBreachToMapsImplicit", [2]),
            new WaystoneInputMod("Implicit", "TowerAdditionalStrongboxChance", [99]),
        ]);
        check(validAndExtraImplicit.Uses == 2, "Verified implicit uses remain intact beside other TowerAdd* implicits");

        // Unknown fields remain unknown; no invented tier/ilvl/type/uses.
        var unknownItem = WaystoneTabletAnalyzer.Analyze("Metadata/Items/Other/Thing", "Mystery Item", true, null, null);
        check(unknownItem.Kind == WaystoneTabletAnalyzer.UnknownKind && unknownItem.Tier == null &&
            unknownItem.AreaLevel == null && unknownItem.TabletType == null && unknownItem.Uses == null &&
            unknownItem.ItemLevel == null && unknownItem.KeepHint == "No mods read", "Unknown item remains unknown");
        var unknownWaystone = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 16)", true, null,
            [new WaystoneInputMod("Explicit", "FutureWaystoneMod", [9])]);
        check(unknownWaystone.Tier == 16 && unknownWaystone.ItemLevel == null && unknownWaystone.UnknownMods == 1 &&
            unknownWaystone.Score == 0 && unknownWaystone.KeepHint == "Unrated (unknown mods)",
            "Unknown mod does not invent flags or score");

        // Profile matching: tier/type/uses, AND/OR clauses, NOT avoidance, unknown fail-closed, panel scope.
        var settings = new WaystoneAnalyzerSettings
        {
            Enabled = true,
            Profiles =
            {
                new WaystoneProfile
                {
                    Id = "keep-waystone", Name = "Keep Waystone", Badge = "KEEP", Enabled = true, Kind = "Waystone",
                    MinTier = 14, RequiredModClauses = { "additional Strongbox+Monster Damage>=20" },
                    AvoidedModClauses = { "Recovery Rate" },
                },
                new WaystoneProfile
                {
                    Id = "breach-tablet", Name = "Breach Tablet", Badge = "BREACH", Enabled = true, Kind = "Tablet",
                    TabletTypes = { "Breach" }, MinUses = 2, RequiredModClauses = { "Breach" },
                    AvoidedModClauses = { "Delirium" },
                },
                new WaystoneProfile { Id = "empty", Name = "Empty", Badge = "ANY", Enabled = true, Kind = "Any" },
            },
        };
        settings.Sanitize();
        var goodWaystone = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80,
        [
            new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30]),
            new WaystoneInputMod("Explicit", "MapAdditionalStrongbox1", [1]),
        ]);
        var avoidedWaystone = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80,
        [
            new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30]),
            new WaystoneInputMod("Explicit", "MapAdditionalStrongbox1", [1]),
            new WaystoneInputMod("Explicit", "MapPlayerRecoveryRate1", [-20]),
        ]);
        var lowTier = goodWaystone with { Tier = 13 };
        var unknownTier = goodWaystone with { Tier = null };
        check(WaystoneAnalyzer.Match(goodWaystone, settings, UiItemPanelKind.Stash)?.Profile.Id == "keep-waystone",
            "Profile required AND group matches");
        check(WaystoneAnalyzer.Match(avoidedWaystone, settings, UiItemPanelKind.Stash) == null,
            "Avoided NOT clause rejects");
        check(WaystoneAnalyzer.Match(lowTier, settings, UiItemPanelKind.Stash) == null &&
            WaystoneAnalyzer.Match(unknownTier, settings, UiItemPanelKind.Stash) == null,
            "Min tier rejects low and unknown tier");
        var tabletLowUses = tablet with { Uses = 1 };
        var tabletUnknownUses = tablet with { Uses = null };
        var ritualTablet = tablet with { TabletType = "Ritual" };
        var avoidedTablet = tablet with
        {
            Mods = [.. tablet.Mods, new WaystoneAnalyzedMod("Implicit", "TowerAddDeliriumToMapsImplicit",
                [2], ["Adds a Mirror of Delirium to a Map\n2 uses remaining"], [], false, true, false, false, "raw")],
        };
        check(WaystoneAnalyzer.Match(tablet, settings, UiItemPanelKind.Npc)?.Profile.Id == "breach-tablet",
            "Tablet type/uses/clauses match");
        check(WaystoneAnalyzer.Match(tabletLowUses, settings, UiItemPanelKind.Npc) == null &&
            WaystoneAnalyzer.Match(tabletUnknownUses, settings, UiItemPanelKind.Npc) == null,
            "Min uses rejects low and unknown uses");
        check(WaystoneAnalyzer.Match(ritualTablet, settings, UiItemPanelKind.Npc) == null, "Tablet type rejects other type");
        check(WaystoneAnalyzer.Match(avoidedTablet, settings, UiItemPanelKind.Npc) == null, "Tablet avoided clause");
        check(WaystoneAnalyzer.Match(goodWaystone, settings, UiItemPanelKind.Inventory) == null &&
            WaystoneAnalyzer.Match(goodWaystone, settings, UiItemPanelKind.Unknown) == null, "Inventory/map-device scope excluded");
        settings.HighlightStash = false;
        check(WaystoneAnalyzer.Match(goodWaystone, settings, UiItemPanelKind.Stash) == null &&
            WaystoneAnalyzer.Match(goodWaystone, settings, UiItemPanelKind.Npc) != null, "Stash/vendor scope switches");
        var missingRequired = goodWaystone with
        {
            Mods = goodWaystone.Mods.Where(m => m.Id != "MapAdditionalStrongbox1").ToArray(),
        };
        check(WaystoneAnalyzer.Match(missingRequired, settings, UiItemPanelKind.Npc) == null,
            "Required group fails when a term is absent");
        var avoidOnly = new WaystoneAnalyzerSettings
        {
            Enabled = true,
            Profiles =
            {
                new WaystoneProfile
                {
                    Id = "avoid-recovery", Name = "Avoid Recovery", Enabled = true, Kind = "Any",
                    AvoidedModClauses = { "Recovery Rate" },
                },
            },
        };
        avoidOnly.Sanitize();
        check(WaystoneAnalyzer.Match(goodWaystone, avoidOnly, UiItemPanelKind.Stash)?.Profile.Id == "avoid-recovery",
            "Avoid-only profile matches when the avoided clause is absent");
        check(WaystoneAnalyzer.Match(avoidedWaystone, avoidOnly, UiItemPanelKind.Stash) == null,
            "Avoid-only profile rejects a matching avoided clause");

        // Settings defaults/sanitize and ItemDetails adapter compatibility.
        var defaults = new WaystoneAnalyzerSettings();
        check(!defaults.Enabled && defaults.HighlightNpc && defaults.HighlightStash && defaults.Profiles.Count == 0,
            "Analyzer is experimental and off by default");
        var dirty = new WaystoneAnalyzerSettings
        {
            Profiles =
            {
                new WaystoneProfile { Name = "bad", Kind = "weird", Color = "nope", MinTier = 99, MinUses = -5,
                    TabletTypes = { " Breach ", "" }, RequiredModClauses = { "  X  ", "" }, AvoidedModClauses = { " Y " } },
            },
        };
        dirty.Sanitize();
        var clean = dirty.Profiles[0];
        check(clean.Kind == "Any" && clean.Color == "#FFD926" && clean.MinTier == 16 && clean.MinUses == 0 &&
            clean.TabletTypes.SequenceEqual(["Breach"]) && clean.RequiredModClauses.SequenceEqual(["X"]) &&
            clean.AvoidedModClauses.SequenceEqual(["Y"]), "Settings sanitize clamps and trims");
        var details = new Poe2Live.ItemDetails(1, Poe2Live.Rarity.Magic, true, "Metadata/Items/Tablet/Test",
            "Waystone (Tier 10)", 0,
            [new Poe2Live.ItemModInfo("MapMonsterDamageIncrease1", [20], ["20% increased Monster Damage"], Poe2Live.AffixKind.Explicit)],
            ItemLevel: 72);
        var adapted = WaystoneAnalyzer.Analyze(details);
        check(adapted.Kind == WaystoneTabletAnalyzer.WaystoneKind && adapted.Tier == 10 && adapted.ItemLevel == 72 &&
            adapted.Mods.Count == 1 && adapted.Mods[0].Kind == "Explicit", "ItemDetails adapter preserves kind/ilvl");
    }
}
