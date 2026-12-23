namespace NotEnoughExiles2.Core.Game;

/// <summary>An affix as supplied to the offline analyzer (kind, internal mod id and rolled values).</summary>
public readonly record struct WaystoneInputMod(string Kind, string Id, IReadOnlyList<int> Values);

/// <summary>One analyzed implicit/explicit affix with translated display lines and raw diagnostics.</summary>
public sealed record WaystoneAnalyzedMod(
    string Kind,
    string Id,
    IReadOnlyList<int> Values,
    IReadOnlyList<string> Lines,
    bool IsUnknown,
    bool IsIncomplete,
    string RawText)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<int> LineRollIndices { get; init; } = [];
}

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
    bool ModsReadable,
    IReadOnlyList<WaystoneAnalyzedMod> Mods)
{
    public int UnknownMods => Mods.Count(m => m.IsUnknown);
    public bool ModsComplete => ModsReadable && Mods.Count > 0 &&
        Mods.All(m => !m.IsUnknown && !m.IsIncomplete && m.Values.Count > 0);
}

/// <summary>
/// Pure, offline analyzer for Waystones (Tier 1-16) and Precursor Tablets. Identification is based on the
/// exact English/base-type names present in the bundled i18n and pricing data (including zh-TW aliases);
/// metadata is reported for later live validation but is not guessed into a classification. Mods are
/// translated through <see cref="ItemModTranslator"/> to factual display lines only (raw technical IDs are
/// retained for diagnostics/probe output and hidden from the overlay); missing values or unknown mods are
/// never filled in or marked complete.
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
        int? uses = null;

        // Unidentified items do not expose mods in game; never surface hidden rolls.
        var readable = identified && affixes is { Count: > 0 };
        if (readable)
        {
            foreach (var input in affixes!)
            {
                var modKind = NormalizeKind(input.Kind);
                var id = input.Id?.Trim() ?? "";
                var values = input.Values?.ToArray() ?? Array.Empty<int>();
                if (id.Length == 0)
                {
                    mods.Add(new WaystoneAnalyzedMod(modKind, "", values, Array.Empty<string>(), true, true, ""));
                    continue;
                }
                if (values.Length == 0 || ItemModTranslator.Shared.StatIdsFor(id)?.Length > values.Length)
                {
                    // Never fabricate zero rolls when the values vector was missing or truncated.
                    mods.Add(new WaystoneAnalyzedMod(modKind, id, values, Array.Empty<string>(), true, true, $"{id} [{string.Join(", ", values)}]"));
                    continue;
                }

                var indices = kind == UnknownKind ? null : new List<int>();
                var rendered = ItemModTranslator.Shared.RenderMod(id, values, indices);
                var rolls = indices == null ? null : new List<int>();
                var lines = new List<string>();
                for (var i = 0; i < rendered.Count; i++)
                {
                    foreach (var part in rendered[i].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (IsRawFallback(part)) continue;
                        lines.Add(part);
                        if (indices != null) rolls!.Add(i < indices.Count ? indices[i] : -1);
                    }
                }
                var unknown = lines.Count == 0;
                var incomplete = unknown;
                if (modKind == "Implicit" && kind == TabletKind && values[0] > 0 && lines.Any(IsUseCountLine))
                    uses = uses is { } current ? Math.Max(current, values[0]) : values[0];
                mods.Add(new WaystoneAnalyzedMod(
                    modKind, id, values, lines, unknown, incomplete,
                    $"{id} [{string.Join(", ", values)}]") { LineRollIndices = rolls ?? [] });
            }
        }

        return new WaystoneTabletAnalysis(
            kind, rawName, english, metadata ?? "", tier, null, tabletType, uses, itemLevel, identified,
            readable, mods);
    }

    private static string NormalizeKind(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "implicit" => "Implicit",
        "explicit" => "Explicit",
        "enchant" => "Enchant",
        _ => string.IsNullOrWhiteSpace(kind) ? "Explicit" : kind.Trim(),
    };

    /// <summary>True when a translated line is just a tablet use-count line.</summary>
    public static bool IsUseCountLine(string line) =>
        line.Contains("use remaining", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("uses remaining", StringComparison.OrdinalIgnoreCase);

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
}
