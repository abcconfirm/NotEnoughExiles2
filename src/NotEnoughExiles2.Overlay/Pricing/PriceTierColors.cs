using NotEnoughExiles2.Overlay.Config;

namespace NotEnoughExiles2.Overlay.Pricing;

/// <summary>Currency-relative price colors adapted from xmrea's PR #25.</summary>
public static class PriceTierColors
{
    // PriceBook uses 1 when no Divine conversion is available.
    public static bool Highlight(double ex, bool thin, double minEx, bool atDivine, double exPerDivine) =>
        !thin && double.IsFinite(ex) && ex > 0 &&
        ex >= (atDivine && double.IsFinite(exPerDivine) && exPerDivine > 1 ? exPerDivine : minEx);

    public static (bool Highlight, uint Color) GroundLabel(GroundItemSettings cfg, double ex, bool thin,
        double exPerChaos, double exPerDivine)
    {
        var highlight = Highlight(ex, thin, cfg.HighlightMinEx, cfg.HighlightAtDivine, exPerDivine);
        // Zero uses the renderer's normal gold highlight on both ground label paths.
        var tiers = cfg.UseCurrencyPriceTiers && !(cfg.HighlightAtDivine && highlight);
        return (highlight, tiers ? Color(ex, exPerChaos, exPerDivine, thin) : 0);
    }

    public static uint Color(double exalted, double exaltedPerChaos, double exaltedPerDivine, bool lowConfidence = false)
    {
        if (!double.IsFinite(exalted) || exalted <= 0) return 0;
        if (lowConfidence) return 0xFF8C8C8Cu;
        if (!double.IsFinite(exaltedPerChaos) || !double.IsFinite(exaltedPerDivine) ||
            exaltedPerChaos <= 1 || exaltedPerDivine <= exaltedPerChaos) return 0;
        var jackpotDivines = Math.Clamp(Math.Round(exaltedPerDivine / exaltedPerChaos), 5, 50);
        if (exalted >= jackpotDivines * exaltedPerDivine) return 0xFFFF4DFFu;
        if (exalted >= exaltedPerDivine) return 0xFF00F0FFu;
        if (exalted >= 4 * exaltedPerChaos) return 0xFFFFD43Bu;
        if (exalted >= exaltedPerChaos) return 0xFF5BB86Au;
        return 0xFF8C8C8Cu;
    }
}
