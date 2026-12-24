using System.Globalization;
using System.Text.RegularExpressions;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;

namespace NotEnoughExiles2.Overlay.Items;

/// <summary>Result of matching an item in an open NPC or Stash UI slot against <see cref="ItemHighlightSettings"/>.</summary>
public readonly record struct ItemHighlightMatch(ItemHighlightRule Rule, string Badge, string Color);

/// <summary>
/// Pure rule evaluator for NPC Vendor &amp; Stash item highlights. Matches item metadata/base name,
/// rarity, socket count, and OR-of-AND mod clauses (with optional numeric thresholds)
/// against both translated English stat lines and internal PoE2 mod IDs with rolled values.
/// </summary>
public static class ItemHighlightEvaluator
{
    private static readonly Regex FirstNumberRegex = new(@"-?\d+", RegexOptions.Compiled);

    public static ItemHighlightMatch? Evaluate(
        Poe2Live.ItemDetails item,
        UiItemPanelKind panel,
        ItemHighlightSettings? settings)
    {
        if (settings is null || !settings.Enabled) return null;
        if (panel == UiItemPanelKind.Unknown) return null;
        if (panel == UiItemPanelKind.Npc && !settings.HighlightNpc) return null;
        if (panel == UiItemPanelKind.Stash && !settings.HighlightStash) return null;
        if (panel == UiItemPanelKind.Merchant && !settings.HighlightMerchant) return null;
        if (settings.Rules is not { Count: > 0 }) return null;

        for (var i = 0; i < settings.Rules.Count; i++)
        {
            var rule = settings.Rules[i];
            if (rule is null || !rule.Enabled) continue;
            if (!ScopeMatches(rule.Scope, panel)) continue;
            if (!MatchesRule(item, rule)) continue;

            var badge = string.IsNullOrWhiteSpace(rule.Badge) ? rule.Name : rule.Badge;
            var color = string.IsNullOrWhiteSpace(rule.Color) ? "#FFD926" : rule.Color;
            return new ItemHighlightMatch(rule, badge, color);
        }

        return null;
    }

    /// <summary>Marks a closed shop tab in the color of its first match, with the number of matching items.</summary>
    public static ItemHighlightMatch? EvaluateTab(IReadOnlyList<Poe2Live.ItemDetails> items, ItemHighlightSettings? settings)
    {
        var matches = items.Select(i => Evaluate(i, UiItemPanelKind.Merchant, settings)).OfType<ItemHighlightMatch>().ToArray();
        return matches.Length == 0 ? null : matches[0] with { Badge = matches.Length.ToString(CultureInfo.InvariantCulture) };
    }

    private static bool ScopeMatches(string? scope, UiItemPanelKind panel) => scope switch
    {
        "Npc" or "npc" or "NPC" => panel == UiItemPanelKind.Npc,
        "Stash" or "stash" => panel == UiItemPanelKind.Stash,
        "Merchant" => panel == UiItemPanelKind.Merchant,
        _ => panel != UiItemPanelKind.Merchant,
    };

    /// <summary>Reads a shop price note such as "~b/o 1 exalted".</summary>
    public static bool TryParsePrice(string? note, out double amount, out string currency)
    {
        amount = 0; currency = "";
        if (note?.Split(' ', StringSplitOptions.RemoveEmptyEntries) is not [var kind, var number, var name] ||
            kind is not ("~b/o" or "~price") ||
            !double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount) || amount <= 0) return false;
        currency = name;
        return true;
    }

    private static bool MatchesRule(Poe2Live.ItemDetails item, ItemHighlightRule rule)
    {
        if (rule.ItemTypes is { Count: > 0 } && !MatchesAnyItemType(item, rule.ItemTypes))
            return false;

        if (rule.Rarities is { Count: > 0 } && !MatchesAnyRarity(item.Rarity, rule.Rarities))
            return false;

        if (rule.MinSockets > 0 && item.Sockets < rule.MinSockets)
            return false;

        if (rule.MaxPrice > 0 && !(TryParsePrice(item.PriceNote, out var price, out var currency) && price <= rule.MaxPrice &&
            currency.Equals(rule.PriceCurrency, StringComparison.OrdinalIgnoreCase)))
            return false;

        if (rule.ModClauses is { Count: > 0 } && !MatchesAnyModClause(item.Mods, rule.ModClauses))
            return false;

        // Require at least one positive criterion so an empty rule never highlights every item.
        var hasCriteria = (rule.ItemTypes is { Count: > 0 })
                          || (rule.Rarities is { Count: > 0 })
                          || rule.MinSockets > 0
                          || rule.MaxPrice > 0
                          || (rule.ModClauses is { Count: > 0 });
        return hasCriteria;
    }

    private static bool MatchesAnyItemType(Poe2Live.ItemDetails item, List<string> types)
    {
        foreach (var raw in types)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var pat = raw.Trim();
            if ((!string.IsNullOrEmpty(item.Metadata) && MatchesPattern(item.Metadata, pat))
                || (!string.IsNullOrEmpty(item.BaseName) && MatchesPattern(item.BaseName, pat)))
                return true;
        }
        return false;
    }

    private static bool MatchesAnyRarity(Poe2Live.Rarity rarity, List<string> rarities)
    {
        var rStr = rarity.ToString();
        foreach (var r in rarities)
            if (string.Equals(r?.Trim(), rStr, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    /// <summary>Reuse the item-highlight mod-clause matcher (OR of AND groups, optional thresholds).</summary>
    public static bool MatchesModClauses(IReadOnlyList<Poe2Live.ItemModInfo>? mods, IReadOnlyList<string>? clauses) =>
        clauses is { Count: > 0 } && MatchesAnyModClause(mods, clauses);

    private static bool MatchesAnyModClause(IReadOnlyList<Poe2Live.ItemModInfo>? mods, IReadOnlyList<string> clauses)
    {
        if (mods is not { Count: > 0 }) return false;

        foreach (var rawClause in clauses)
        {
            if (string.IsNullOrWhiteSpace(rawClause)) continue;
            var parts = rawClause.Split('+', StringSplitOptions.TrimEntries);
            if (parts.Length == 0) continue;

            var allTermsOk = true;
            foreach (var part in parts)
            {
                if (!TrySplitTerm(part, out var needle, out var op, out var threshold) || string.IsNullOrEmpty(needle))
                {
                    allTermsOk = false;
                    break;
                }

                if (!AnyModMatchesTerm(mods, needle, op, threshold))
                {
                    allTermsOk = false;
                    break;
                }
            }

            if (allTermsOk) return true;
        }

        return false;
    }

    private static bool AnyModMatchesTerm(
        IReadOnlyList<Poe2Live.ItemModInfo> mods,
        string needle,
        string? op,
        int threshold)
    {
        for (var i = 0; i < mods.Count; i++)
        {
            var m = mods[i];
            if (m.TranslatedLines is { Count: > 0 })
            {
                for (var l = 0; l < m.TranslatedLines.Count; l++)
                {
                    var line = m.TranslatedLines[l];
                    if (string.IsNullOrEmpty(line)) continue;
                    if (!MatchesPattern(line, needle)) continue;
                    if (op is null || CheckLineOrValues(line, m.Values, op, threshold))
                        return true;
                }
            }

            if (!string.IsNullOrEmpty(m.ModId) && MatchesPattern(m.ModId, needle))
            {
                if (op is null || CheckValues(m.Values, op, threshold))
                    return true;
            }
        }
        return false;
    }

    private static bool CheckLineOrValues(string line, IReadOnlyList<int>? values, string op, int threshold)
    {
        var match = FirstNumberRegex.Match(line);
        if (match.Success && int.TryParse(match.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lineVal))
            return Compare(lineVal, op, threshold);

        return CheckValues(values, op, threshold);
    }

    private static bool CheckValues(IReadOnlyList<int>? values, string op, int threshold)
    {
        if (values is not { Count: > 0 }) return false;
        for (var i = 0; i < values.Count; i++)
            if (Compare(values[i], op, threshold))
                return true;
        return false;
    }

    private static bool Compare(int actual, string op, int target) => op switch
    {
        ">=" => actual >= target,
        "<=" => actual <= target,
        _ => false,
    };

    private static bool TrySplitTerm(string term, out string needle, out string? op, out int threshold)
    {
        needle = string.Empty;
        op = null;
        threshold = 0;
        var trimmed = term.Trim();
        if (trimmed.Length == 0) return false;

        var geIdx = trimmed.IndexOf(">=", StringComparison.Ordinal);
        var leIdx = trimmed.IndexOf("<=", StringComparison.Ordinal);
        var opIdx = geIdx >= 0 ? geIdx : leIdx;
        if (opIdx < 0)
        {
            needle = trimmed;
            return true;
        }

        op = geIdx >= 0 ? ">=" : "<=";
        needle = trimmed[..opIdx].Trim();
        var numStr = trimmed[(opIdx + 2)..].Trim();
        if (needle.Length == 0 || !int.TryParse(numStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out threshold))
            return false;

        return true;
    }

    private static bool MatchesPattern(string text, string pattern) =>
        WildcardMatcher.HasWildcard(pattern) ? WildcardMatcher.IsLikeMatch(text, pattern)
        : text.Contains(pattern, StringComparison.OrdinalIgnoreCase);
}
