using System.Globalization;
using System.Text.RegularExpressions;

namespace NotEnoughExiles2.Core.Game;

public sealed record RitualTribute(int? Balance, int? RerollCost, int? RerollsRemaining)
{
    // PoE can use a locale-specific thousands separator even with English labels.
    public static int? ParseAmount(string text, bool reroll = false)
    {
        var match = Regex.Match(text.Trim(),
            (reroll ? @"^Reroll[^\r\n]*\s+Cost:\s*" : "^") +
            @"(?<amount>[0-9]{1,3}(?:[.,\p{Zs}][0-9]{3})+|[0-9]+)\s+Tribute$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success) return null;
        var digits = Regex.Replace(match.Groups["amount"].Value, "[^0-9]", "");
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
    }
}

public readonly record struct RitualCosts(int? Purchase, int? Defer);
public readonly record struct RitualOffer(int Amount, int Original, bool Deferring)
{
    public static bool TryDecode(ReadOnlySpan<byte> data, out RitualOffer offer)
    {
        offer = default;
        if (data.Length <= Poe2.Ritual.DeferMode) return false;
        int cost = BitConverter.ToInt32(data[Poe2.Ritual.DisplayedCost..]);
        int original = BitConverter.ToUInt16(data[Poe2.Ritual.OriginalCost..]);
        byte mode = data[Poe2.Ritual.DeferMode];
        if (mode > 1 || cost <= 0 || original == 0 || BitConverter.ToUInt16(data[Poe2.Ritual.CostCopy..]) != cost)
            return false;
        offer = new(cost, original, mode == 1);
        return true;
    }

    // The original price can be much higher than the current discounted purchase price.
    public RitualCosts Merge(RitualCosts prior) =>
        Deferring ? prior with { Defer = Amount } : prior with { Purchase = Amount };
}

public sealed partial class Poe2Live
{
    // Switching defer mode can recreate the tiles. The reward entities stay the same.
    private (nint Panel, int? Remaining, int? Balance) _ritualPage;
    private Dictionary<(nint Item, int Original), RitualCosts> _ritualPrices = new();

    private RitualTribute ReadRitualTribute(nint panel)
    {
        string Label(int offset)
        {
            var el = Ptr(panel + offset);
            return el != 0 && Ptr(el + Poe2.UiElement.Self) == el ? ReadStdWString(el + Poe2.UiElement.Text).Trim() : "";
        }
        var balance = RitualTribute.ParseAmount(Label(Poe2.Ritual.BalanceLabel));
        if (!_reader.TryReadStruct<int>(panel + Poe2.Ritual.Balance, out var raw) || balance != raw)
            balance = null;
        var cost = RitualTribute.ParseAmount(Label(Poe2.Ritual.RerollTooltip), reroll: true);
        int? left = int.TryParse(Label(Poe2.Ritual.RerollsLabel), NumberStyles.None,
            CultureInfo.InvariantCulture, out var count) && count <= 99 ? count : null;
        return new(balance, cost, left);
    }

    /// <summary>Screen areas of the balance label and the reroll button (parent of its count label) on the last
    /// read page, so the overlay can keep them visible. Labels are padded by their own height.</summary>
    public List<(float X, float Y, float W, float H)> ReadRitualHeaderRects(float winW, float winH)
    {
        var rects = new List<(float X, float Y, float W, float H)>();
        foreach (var offset in new[] { Poe2.Ritual.BalanceLabel, Poe2.Ritual.RerollsLabel })
        {
            var el = Ptr(_ritualPage.Panel + offset);
            if (el != 0 && Ptr(el + Poe2.UiElement.Self) == el &&
                TryUiElementRect(el, winW, winH, out var x, out var y, out var w, out var h))
                rects.Add((x - h, y - h, w + 2 * h, 3 * h));
            var button = offset == Poe2.Ritual.RerollsLabel && el != 0 ? Ptr(el + Poe2.UiElement.Parent) : 0;
            if (button != 0 && button != _ritualPage.Panel &&
                TryUiElementRect(button, winW, winH, out x, out y, out w, out h))
                rects.Add((x, y, w, h));
        }
        return rects;
    }

    private bool TryReadRitualOffer(nint tile, nint item, out RitualOffer offer)
    {
        offer = default;
        var address = Ptr(tile + Poe2.Ritual.TileOffer);
        Span<byte> data = stackalloc byte[Poe2.Ritual.DeferMode + 1];
        return address != 0 && _reader.TryReadBytes(address, data) == data.Length &&
               Ptr(tile + Poe2.Ritual.TileSlotItem) == item && RitualOffer.TryDecode(data, out offer);
    }
}
