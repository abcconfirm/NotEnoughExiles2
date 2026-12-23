using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Items;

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

        // Waystone card: factual translated lines, no raw technical IDs, no score/keep/avoid verdicts.
        var waystone = WaystoneTabletAnalyzer.Analyze(
            "Metadata/Items/Map/TestWaystone", "Waystone (Tier 15)", true, 80,
            [
                new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30, 5, 2]),
                new WaystoneInputMod("Explicit", "MapAdditionalStrongbox1", [1, 5, 2]),
                new WaystoneInputMod("Explicit", "MapPlayerRecoveryRate1", [-20, 5, 2]),
                new WaystoneInputMod("Explicit", "MysteryWaystoneMod", [7]),
            ]);
        check(waystone.Kind == WaystoneTabletAnalyzer.WaystoneKind && waystone.Tier == 15 && waystone.AreaLevel == null &&
            waystone.ItemLevel == 80 && waystone.Uses == null && waystone.TabletType == null, "Waystone header fields");
        check(waystone.Mods.Count == 4 && waystone.Mods[0].Lines.Any(l => l.Contains("Monster Damage")) &&
            waystone.Mods[1].Lines.Any(l => l.Contains("Strongbox")) &&
            waystone.Mods[2].Lines.Any(l => l.Contains("Recovery Rate")),
            "Waystone mods translate to factual lines with rolls");
        var mystery = waystone.Mods[3];
        check(mystery.Id == "MysteryWaystoneMod" && mystery.IsUnknown && mystery.IsIncomplete &&
            mystery.Lines.Count == 0 && mystery.RawText == "MysteryWaystoneMod [7]",
            "Unknown mod keeps raw diagnostics only, no fabricated translation");
        check(waystone.ModsReadable && !waystone.ModsComplete && waystone.UnknownMods == 1,
            "Unknown mod makes the item's mods incomplete");
        var waystoneCard = WaystoneAnalyzer.BuildHoverCard(waystone, "2 ex");
        check(waystoneCard.Title == "Waystone · Tier 15 · ilvl 80", "Waystone card title has available factual fields");
        check(waystoneCard.Lines.Select(l => l.Text).Any(l => l.Contains("Monster Damage")) &&
            waystoneCard.Lines.Select(l => l.Text).Any(l => l.Contains("Recovery Rate")) &&
            waystoneCard.Lines.Select(l => l.Text).Contains("Unrecognized mod"),
            "Waystone card lists translated lines and marks unrecognized mods");
        check(!waystoneCard.Lines.Select(l => l.Text).Any(l => l.Contains("MysteryWaystoneMod") || l.Contains("map_") || l.Contains("Score") ||
            l.Contains("Avoid") || l.Contains("Keep") || l.Contains("Reward") ||
            l.Contains("Area level") || l.StartsWith("Base:", StringComparison.Ordinal) || l.Contains("?")),
            "Waystone card hides raw IDs, verdicts, unavailable fields and redundant lines");
        check(waystoneCard.Lines.Select(l => l.Text).Any(l => l.StartsWith("Base estimate: 2 ex", StringComparison.Ordinal) &&
            l.Contains("base item only")), "Optional base-item estimate remains labelled");
        var profiledWaystoneCard = WaystoneAnalyzer.BuildHoverCard(waystone, null, "My Profile");
        check(profiledWaystoneCard.Lines[0].Text == "Profile: My Profile", "Card states explicit user profile match");

        check(waystoneCard.Lines.Any(l => l.Text.StartsWith("Dangerous · ") && l.Text.Contains("Monster Damage") && l.Color == 0xFFFF7777) &&
            waystoneCard.Lines.Any(l => l.Text.StartsWith("Dangerous · ") && l.Text.Contains("Recovery Rate")) &&
            waystoneCard.Lines.Any(l => l.Text.StartsWith("Good · ") && l.Text.Contains("Strongbox")) &&
            waystoneCard.Lines.Single(l => l.Text == "Unrecognized mod").Color == 0, "Hover rates signed rolls and keeps unknown mods neutral");
        var ratings = new WaystoneRatings
        {
            Mods = new() { ["MapMonsterDamageIncrease1"] = "Annoying", ["MapPlayerRecoveryRate1"] = "Neutral" },
            Colors = new() { ["Annoying"] = "#112233" }
        };
        var custom = WaystoneAnalyzer.BuildHoverCard(waystone, null, ratings: ratings);
        check(ratings.Valid() && custom.Lines.Any(l => l.Text.StartsWith("Annoying · ") && l.Color == 0xFF112233) &&
            custom.Lines.Single(l => l.Text.Contains("Recovery Rate")).Color == 0, "Per-mod rating, colour and neutral overrides");
        check(!new WaystoneRatings { Mods = new() { ["MapMonsterDamageIncrease1"] = "bad" } }.Valid() &&
            !new WaystoneRatings { Mods = new() { ["MysteryWaystoneMod"] = "Good" } }.Valid() &&
            !new WaystoneRatings { Colors = new() { ["Great"] = "#ff0000\n" } }.Valid() &&
            !new WaystoneRatings { Mods = null }.Valid(), "Reject invalid rating settings");
        var mixed = WaystoneTabletAnalyzer.Analyze("", "Waystone", true, null,
            [new("Explicit", "MapMonsterPhysicalReflection", [5, 10]), new("Explicit", "MapPlayerTemporalChains1", [1, 2, 3]),
             new("Explicit", "MapPlayerMaximumResists1", [-5, 2, 3]), new("Explicit", "MapMonsterDamageIncrease1", [-1, 5, 2])]);
        var mixedLines = WaystoneAnalyzer.BuildHoverCard(mixed, null).Lines;
        check(mixedLines.Any(l => l.Text.StartsWith("Annoying · ") && l.Text.Contains("Temporal Chains")) &&
            mixedLines.Any(l => l.Text.StartsWith("Dangerous · ") && l.Text.Contains("Resistances")) &&
            mixedLines.Any(l => l.Text.StartsWith("Dangerous · ") && l.Text.Contains("reflect", StringComparison.OrdinalIgnoreCase)) &&
            !mixedLines.Any(l => l.Text.StartsWith("Dangerous · ") && l.Text.Contains("Monster Damage")),
            "Translated lines use the correct roll even when earlier stat descriptions are absent");
        check(WaystoneRatings.Default("map_item_drop_quantity_+%", -1) == null &&
            WaystoneRatings.Default("map_monsters_damage_+%", 0) == null &&
            WaystoneRatings.Default("map_player_life_and_es_recovery_speed_+%_final", 20) == null,
            "Do not rate opposite or zero rolls");
        var rewards = WaystoneTabletAnalyzer.Analyze("", "Ritual Tablet", true, null,
            [new("Explicit", "TowerRitualChanceForNoCost", [500, 1])]);
        check(WaystoneAnalyzer.BuildHoverCard(rewards, null).Lines.Any(l => l.Text.StartsWith("Great · ")),
            "Free Ritual rewards are Great");

        // Positive/negative roll direction and tablet uses.
        var tablet = WaystoneTabletAnalyzer.Analyze(
            "Metadata/Items/Tablet/TestBreach", "Breach Tablet", true, 82,
            [
                new WaystoneInputMod("Implicit", "TowerAddBreachToMapsImplicit", [3]),
                new WaystoneInputMod("Explicit", "TowerBreachRareMonsterIncrease", [1]),
            ]);
        check(tablet.Kind == WaystoneTabletAnalyzer.TabletKind && tablet.TabletType == "Breach" && tablet.Uses == 3 &&
            tablet.Tier == null && tablet.AreaLevel == null && tablet.ModsComplete,
            "Tablet type, implicit uses and complete translated mods");
        check(tablet.Mods[0].Lines.Any(l => l.Contains("Breach")) &&
            tablet.Mods[0].Lines.Any(l => l.Contains("3 uses remaining")),
            "Tablet implicit translation includes description and uses line");
        var tabletCard = WaystoneAnalyzer.BuildHoverCard(tablet, null);
        check(tabletCard.Title == "Tablet · Breach · 3 uses · ilvl 82", "Tablet title includes type/uses/ilvl");
        check(tabletCard.Lines.Select(l => l.Text).Any(l => l.Contains("Breach")) &&
            !tabletCard.Lines.Select(l => l.Text).Any(l => WaystoneTabletAnalyzer.IsUseCountLine(l)) &&
            !tabletCard.Lines.Select(l => l.Text).Any(l => l.Contains("Area level") || l.Contains("Score") || l.Contains("Danger")),
            "Tablet card hides unavailable/redundant lines and keeps factual mods");

        // Unavailable uses/area level/ilvl stay hidden (no unknown/placeholder lines).
        var noUses = WaystoneTabletAnalyzer.Analyze("meta", "Breach Tablet", true, null,
            [new WaystoneInputMod("Explicit", "TowerBreachRareMonsterIncrease", [1])]);
        check(noUses.Uses == null && noUses.ItemLevel == null, "Unavailable tablet fields stay null");
        var noUsesCard = WaystoneAnalyzer.BuildHoverCard(noUses, null);
        check(noUsesCard.Title == "Tablet · Breach" &&
            !noUsesCard.Lines.Select(l => l.Text).Any(l => l.Contains("uses", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("Area level") || l.Contains("ilvl") || l.Contains("unknown") || l.Contains('?')),
            "Unavailable uses/area level/ilvl are hidden from the card");

        // Untranslated mods and missing roll values are never filled in or shown raw.
        var untranslated = WaystoneTabletAnalyzer.Analyze("meta", "Breach Tablet", true, 82,
            [new WaystoneInputMod("Explicit", "TowerDroppedItemQuantityIncrease1", [12])]);
        check(untranslated.Mods.Count == 1 && untranslated.Mods[0].IsUnknown && untranslated.Mods[0].IsIncomplete &&
            untranslated.Mods[0].Lines.Count == 0 && !untranslated.ModsComplete,
            "Untranslated mod is marked incomplete and has no display lines");
        var untranslatedCard = WaystoneAnalyzer.BuildHoverCard(untranslated, null);
        check(untranslatedCard.Lines.Single().Text == "Good · Item quantity +12%" &&
            !untranslatedCard.Lines.Select(l => l.Text).Any(l => l.Contains("TowerDroppedItemQuantityIncrease1") || l.Contains("map_item_drop")),
            "Card hides raw technical IDs for untranslated mods");
        var missingValues = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80,
            [new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [])]);
        check(missingValues.Mods.Count == 1 && missingValues.Mods[0].IsUnknown && missingValues.Mods[0].IsIncomplete &&
            missingValues.Mods[0].Lines.Count == 0 && !missingValues.ModsComplete,
            "Missing roll values are not fabricated as zero");
        check(!WaystoneAnalyzer.BuildHoverCard(missingValues, null).Lines.Any(l => l.Text.Contains("0%")),
            "Missing roll values do not display guessed zeroes");

        var truncated = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80,
            [new WaystoneInputMod("Explicit", "MapDroppedItemQuantityIncrease1", [12])]);
        check(!truncated.ModsComplete && truncated.Mods.Single().Lines.Count == 0,
            "Missing rarity roll on a quantity/rarity mod must not become a zero roll");

        // Unidentified/missing/partial mod reads stay explicitly unavailable.
        var unidentified = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", false, 80,
            [new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30, 5, 2])]);
        check(!unidentified.ModsReadable && !unidentified.ModsComplete && unidentified.Mods.Count == 0 &&
            unidentified.Uses == null, "Unidentified item exposes no mods or uses");
        check(WaystoneAnalyzer.BuildHoverCard(unidentified, null).Lines.Any(l => l.Text.Contains("Unidentified")),
            "Unidentified card states mods not read");
        var missingMods = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80, null);
        check(!missingMods.ModsReadable && !missingMods.ModsComplete &&
            WaystoneAnalyzer.BuildHoverCard(missingMods, null).Lines.Select(l => l.Text).Contains("Mods not read"),
            "Missing mods read fails closed and card says mods not read");
        var partialMods = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80,
            [
                new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30, 5, 2]),
                new WaystoneInputMod("Explicit", "", [0]),
            ]);
        check(partialMods.ModsReadable && !partialMods.ModsComplete && partialMods.UnknownMods == 1 &&
            partialMods.Mods[1].IsUnknown && partialMods.Mods[1].IsIncomplete,
            "Blank/partial mod entry makes mods incomplete");
        check(WaystoneAnalyzer.BuildHoverCard(partialMods, null).Lines.Select(l => l.Text).Contains("Unrecognized mod"),
            "Partial mods remain visible as unrecognized without raw IDs");

        // Unknown item stays unknown, no invented fields.
        var unknownItem = WaystoneTabletAnalyzer.Analyze("Metadata/Items/Other/Thing", "Mystery Item", true, null, null);
        check(unknownItem.Kind == WaystoneTabletAnalyzer.UnknownKind && unknownItem.Tier == null &&
            unknownItem.AreaLevel == null && unknownItem.TabletType == null && unknownItem.Uses == null &&
            unknownItem.ItemLevel == null && !unknownItem.ModsComplete, "Unknown item remains unknown");

        // Profile matching: factual filters, AND/OR clauses, thresholds, avoidance, unknown fail-closed, panel scope.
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
            new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30, 5, 2]),
            new WaystoneInputMod("Explicit", "MapAdditionalStrongbox1", [1, 5, 2]),
        ]);
        var lowRollWaystone = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80,
        [
            new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [10, 5, 2]),
            new WaystoneInputMod("Explicit", "MapAdditionalStrongbox1", [1, 5, 2]),
        ]);
        var avoidedWaystone = WaystoneTabletAnalyzer.Analyze("meta", "Waystone (Tier 15)", true, 80,
        [
            new WaystoneInputMod("Explicit", "MapMonsterDamageIncrease1", [30, 5, 2]),
            new WaystoneInputMod("Explicit", "MapAdditionalStrongbox1", [1, 5, 2]),
            new WaystoneInputMod("Explicit", "MapPlayerRecoveryRate1", [-20, 5, 2]),
        ]);
        var lowTier = goodWaystone with { Tier = 13 };
        var unknownTier = goodWaystone with { Tier = null };
        check(goodWaystone.ModsComplete && goodWaystone.UnknownMods == 0, "Known translated fixture mods are complete");
        check(WaystoneAnalyzer.Match(goodWaystone, settings, UiItemPanelKind.Stash)?.Profile.Id == "keep-waystone",
            "Profile required AND group matches verified rolls");
        check(WaystoneAnalyzer.Match(lowRollWaystone, settings, UiItemPanelKind.Stash) == null,
            "Required threshold rejects low roll");
        check(WaystoneAnalyzer.Match(avoidedWaystone, settings, UiItemPanelKind.Stash) == null,
            "Avoided NOT clause rejects");
        check(WaystoneAnalyzer.Match(lowTier, settings, UiItemPanelKind.Stash) == null &&
            WaystoneAnalyzer.Match(unknownTier, settings, UiItemPanelKind.Stash) == null,
            "Min tier rejects low and unknown tier");

        var avoidedTablet = tablet with
        {
            Mods = [.. tablet.Mods, new WaystoneAnalyzedMod("Implicit", "TowerAddDeliriumToMapsImplicit",
                [2], ["Adds a Mirror of Delirium to a Map"], false, false, "raw")],
        };
        var tabletLowUses = tablet with { Uses = 1 };
        var tabletUnknownUses = tablet with { Uses = null };
        var ritualTablet = tablet with { TabletType = "Ritual" };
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

        // Factual kind/tier filters still work without mod clauses, even when mods are unavailable.
        var factualSettings = new WaystoneAnalyzerSettings
        {
            Enabled = true,
            Profiles =
            {
                new WaystoneProfile
                {
                    Id = "tier10-waystone", Name = "Tier 10+ Waystone", Badge = "T10+", Enabled = true, Kind = "Waystone",
                    MinTier = 10,
                },
            },
        };
        factualSettings.Sanitize();
        var belowFactual = goodWaystone with { Tier = 9 };
        check(WaystoneAnalyzer.Match(unidentified, factualSettings, UiItemPanelKind.Stash)?.Profile.Id == "tier10-waystone" &&
            WaystoneAnalyzer.Match(belowFactual, factualSettings, UiItemPanelKind.Stash) == null,
            "Factual kind/tier filters stay active without mod clauses");

        // Negative-only profile matches complete readable mods and fails closed on missing/partial/unknown mods.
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
            "Negative-only profile matches when the avoided clause is absent from complete mods");
        check(WaystoneAnalyzer.Match(avoidedWaystone, avoidOnly, UiItemPanelKind.Stash) == null,
            "Negative-only profile rejects a matching avoided clause");
        foreach (var (label, incomplete) in new[]
        {
            ("unidentified", unidentified),
            ("missing", missingMods),
            ("partial", partialMods),
            ("unknown mod", waystone),
            ("untranslated", untranslated),
            ("missing values", missingValues),
        })
        {
            check(WaystoneAnalyzer.Match(incomplete, avoidOnly, UiItemPanelKind.Stash) == null,
                $"Negative-only profile fails closed for {label} mods");
        }
        check(WaystoneAnalyzer.Match(waystone, settings, UiItemPanelKind.Stash) == null,
            "Required/avoided profile does not label an item with unidentified mods");
        var avoidThreshold = new WaystoneAnalyzerSettings
        {
            Enabled = true,
            Profiles =
            {
                new WaystoneProfile
                {
                    Id = "avoid-high-damage", Name = "Avoid high damage", Enabled = true, Kind = "Waystone",
                    AvoidedModClauses = { "Monster Damage>=20" },
                },
            },
        };
        avoidThreshold.Sanitize();
        check(WaystoneAnalyzer.Match(goodWaystone, avoidThreshold, UiItemPanelKind.Stash) == null &&
            WaystoneAnalyzer.Match(lowRollWaystone, avoidThreshold, UiItemPanelKind.Stash)?.Profile.Id == "avoid-high-damage",
            "Avoided threshold rejects high verified roll and allows low roll");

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
            [new Poe2Live.ItemModInfo("MapMonsterDamageIncrease1", [20, 5, 2], ["20% increased Monster Damage"], Poe2Live.AffixKind.Explicit)],
            ItemLevel: 72);
        var adapted = WaystoneAnalyzer.Analyze(details);
        check(adapted.Kind == WaystoneTabletAnalyzer.WaystoneKind && adapted.Tier == 10 && adapted.ItemLevel == 72 &&
            adapted.Mods.Count == 1 && adapted.Mods[0].Kind == "Explicit" && adapted.ModsComplete,
            "ItemDetails adapter preserves kind/ilvl and complete mods");

        // Hover timing policy: fast initial/active refresh, bounded stationary refresh (never 1.5s/3s stalls).
        var movedMs = RadarApp.HoverRefreshMs(showingChip: false, cursorMoved: true);
        var showingMs = RadarApp.HoverRefreshMs(showingChip: true, cursorMoved: false);
        var idleMs = RadarApp.HoverRefreshMs(showingChip: false, cursorMoved: false);
        check(movedMs == RadarApp.HoverActiveRefreshMs && showingMs == RadarApp.HoverActiveRefreshMs &&
            movedMs < 500 && showingMs < 500 && idleMs == RadarApp.HoverIdleRefreshMs &&
            idleMs > 0 && idleMs <= 600 && movedMs < idleMs,
            "Hover refresh is fast while moving/showing and bounded while stationary");
    }
}
