using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;

namespace NotEnoughExiles2.Overlay.Items;

public readonly record struct WaystoneProfileMatch(WaystoneProfile Profile, string Badge, string Color);
public sealed record WaystoneHoverInfo(WaystoneTabletAnalysis Analysis, string? BaseEstimate, string? ProfileName = null);
public sealed record WaystoneMatchRow(string Panel, WaystoneTabletAnalysis Analysis, string ProfileName,
    string Badge, string Color, string? BaseEstimate);
public sealed record WaystoneSnapshot(IReadOnlyList<WaystoneMatchRow> Matches, bool Complete)
{
    public static readonly WaystoneSnapshot Empty = new([], false);
}

/// <summary>Overlay-side bridge: adapts live item reads to the pure Core analyzer and evaluates profiles.</summary>
public static class WaystoneAnalyzer
{
    public static WaystoneTabletAnalysis Analyze(Poe2Live.ItemDetails item)
    {
        var affixes = new List<WaystoneInputMod>(item.Mods?.Count ?? 0);
        if (item.Mods is { Count: > 0 })
            foreach (var mod in item.Mods)
                affixes.Add(new WaystoneInputMod(mod.Kind.ToString(), mod.ModId, mod.Values?.ToArray() ?? Array.Empty<int>()));
        return WaystoneTabletAnalyzer.Analyze(item.Metadata, item.BaseName, item.Identified, item.ItemLevel, affixes);
    }

    public static WaystoneTabletAnalysis Analyze(Poe2Live.ItemInspection? inspection, string? baseName, bool identified)
    {
        var affixes = new List<WaystoneInputMod>(inspection?.Affixes.Count ?? 0);
        if (inspection?.Affixes is { Count: > 0 })
            foreach (var affix in inspection.Affixes)
                affixes.Add(new WaystoneInputMod(affix.Kind.ToString(), affix.Id, affix.Values?.ToArray() ?? Array.Empty<int>()));
        return WaystoneTabletAnalyzer.Analyze(inspection?.Metadata, baseName, identified, inspection?.ItemLevel, affixes);
    }

    /// <summary>First enabled profile matching this analysis and panel scope. Factual filters fail closed on
    /// unknown fields; mod clauses require complete readable mods, so negative-only profiles never match when
    /// mods are unidentified, missing or incomplete.</summary>
    public static WaystoneProfileMatch? Match(WaystoneTabletAnalysis analysis, WaystoneAnalyzerSettings? settings,
        UiItemPanelKind? panel = null)
    {
        if (settings is not { Enabled: true } || analysis.Kind == WaystoneTabletAnalyzer.UnknownKind) return null;
        if (panel is { } kind)
        {
            if (kind == UiItemPanelKind.Npc && !settings.HighlightNpc) return null;
            if (kind == UiItemPanelKind.Stash && !settings.HighlightStash) return null;
            if (kind is UiItemPanelKind.Inventory or UiItemPanelKind.Merchant or UiItemPanelKind.Unknown) return null;
        }
        if (settings.Profiles is not { Count: > 0 }) return null;

        foreach (var profile in settings.Profiles)
        {
            if (profile is null || !profile.Enabled) continue;
            var profileKind = profile.Kind ?? "Any";
            if (!profileKind.Equals("Any", StringComparison.OrdinalIgnoreCase) &&
                !profileKind.Equals(analysis.Kind, StringComparison.OrdinalIgnoreCase)) continue;

            var hasCriteria = !profileKind.Equals("Any", StringComparison.OrdinalIgnoreCase) || profile.MinTier > 0 ||
                profile.TabletTypes is { Count: > 0 } || profile.MinUses > 0 ||
                profile.RequiredModClauses is { Count: > 0 } || profile.AvoidedModClauses is { Count: > 0 };
            if (!hasCriteria) continue;

            if (analysis.Kind == WaystoneTabletAnalyzer.WaystoneKind)
            {
                if (profile.TabletTypes is { Count: > 0 } || profile.MinUses > 0) continue;
                if (profile.MinTier > 0 && (analysis.Tier is null || analysis.Tier < profile.MinTier)) continue;
            }
            else if (analysis.Kind == WaystoneTabletAnalyzer.TabletKind)
            {
                if (profile.MinTier > 0) continue;
                if (profile.TabletTypes is { Count: > 0 } &&
                    (analysis.TabletType is null || !profile.TabletTypes.Any(t =>
                        string.Equals(t?.Trim(), analysis.TabletType, StringComparison.OrdinalIgnoreCase)))) continue;
                if (profile.MinUses > 0 && (analysis.Uses is null || analysis.Uses < profile.MinUses)) continue;
            }
            else continue;

            var hasModCriteria = profile.RequiredModClauses is { Count: > 0 } || profile.AvoidedModClauses is { Count: > 0 };
            if (hasModCriteria)
            {
                if (!analysis.ModsComplete) continue;
                var mods = analysis.Mods.Select(m =>
                    new Poe2Live.ItemModInfo(m.Id, m.Values, m.Lines)).ToArray();
                if (profile.RequiredModClauses is { Count: > 0 } &&
                    !ItemHighlightEvaluator.MatchesModClauses(mods, profile.RequiredModClauses)) continue;
                if (profile.AvoidedModClauses is { Count: > 0 } &&
                    ItemHighlightEvaluator.MatchesModClauses(mods, profile.AvoidedModClauses)) continue;
            }

            var badge = string.IsNullOrWhiteSpace(profile.Badge) ? profile.Name : profile.Badge;
            var color = string.IsNullOrWhiteSpace(profile.Color) ? "#FFD926" : profile.Color;
            return new WaystoneProfileMatch(profile, badge, color);
        }
        return null;
    }

    public static string BuildTitle(WaystoneTabletAnalysis analysis)
    {
        var isWaystone = analysis.Kind == WaystoneTabletAnalyzer.WaystoneKind;
        var parts = new List<string>(4) { isWaystone ? "Waystone" : "Tablet" };
        if (isWaystone)
        {
            if (analysis.Tier is { } tier) parts.Add($"Tier {tier}");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(analysis.TabletType)) parts.Add(analysis.TabletType);
            if (analysis.Uses is { } uses) parts.Add($"{uses} use{(uses == 1 ? "" : "s")}");
        }
        if (analysis.ItemLevel is { } ilvl) parts.Add($"ilvl {ilvl}");
        return string.Join(" · ", parts);
    }

    /// <summary>Compact factual overlay card: only available name/tier/type fields, translated mod lines,
    /// explicit profile match, and the optional labelled base-item estimate. Raw technical IDs never appear.</summary>
    public static (string Title, (string Text, uint Color)[] Lines) BuildHoverCard(WaystoneTabletAnalysis analysis, string? baseEstimate,
        string? profileName = null, WaystoneRatings? ratings = null)
    {
        ratings ??= new();
        var title = BuildTitle(analysis);
        var lines = new List<(string, uint)>(analysis.Mods.Count + 3);
        if (!string.IsNullOrWhiteSpace(profileName)) lines.Add(($"Profile: {profileName}", 0));
        if (analysis.Mods.Count == 0)
        {
            lines.Add((analysis.Identified ? "Mods not read" : "Unidentified · mods not read", 0));
        }
        else
        {
            foreach (var mod in analysis.Mods)
            {
                var stats = ItemModTranslator.Shared.StatIdsFor(mod.Id);
                if (mod.IsUnknown)
                {
                    // These bundled stat IDs have no English template. Show only complete, unambiguous rolls.
                    if (stats is { Length: > 0 } && stats.Length == mod.Values.Count && stats.All(s => StatLabel(s) != null))
                    {
                        for (var i = 0; i < stats.Length; i++)
                            lines.Add(ratings.Line(mod.Id, stats[i], mod.Values[i], $"{StatLabel(stats[i])} {mod.Values[i]:+0;-0;0}%"));
                    }
                    else lines.Add(("Unrecognized mod", 0));
                    continue;
                }
                for (var i = 0; i < mod.Lines.Count; i++)
                {
                    var text = mod.Lines[i];
                    if (analysis.Uses != null && WaystoneTabletAnalyzer.IsUseCountLine(text)) continue;
                    var index = i < mod.LineRollIndices.Count ? mod.LineRollIndices[i] : -1;
                    lines.Add(stats != null && index >= 0 && index < stats.Length && index < mod.Values.Count
                        ? ratings.Line(mod.Id, stats[index], mod.Values[index], text)
                        : ratings.Line(mod.Id, "", 0, text));
                }
                if (mod.IsIncomplete) lines.Add(("Partial mod info", 0));
            }
        }
        if (!string.IsNullOrWhiteSpace(baseEstimate))
            lines.Add(($"Base estimate: {baseEstimate} (base item only, not mod-specific)", 0));
        return (title, lines.ToArray());
    }

    internal static string? StatLabel(string stat) => stat switch
    {
        "map_item_drop_quantity_+%" => "Item quantity",
        "map_item_drop_rarity_+%" => "Item rarity",
        "map_pack_size_+%" => "Pack size",
        "map_number_of_magic_packs_+%" => "Magic packs",
        "map_number_of_rare_packs_+%" => "Rare packs",
        _ => null
    };
}
