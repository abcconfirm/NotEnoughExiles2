namespace POE2Radar.Core.Game;

/// <summary>
/// Cached, read-only panel signals reused by the map-visibility feature. They only interpret
/// already-validated UiElement text/flags and the existing item-panel classifier; no new offsets.
/// </summary>
public sealed partial class Poe2Live
{
    /// <summary>One visible-tree indicator pass: reward-shop signatures + whether any item-panel
    /// caption is present (so the heavier item-slot classifier only runs when it could match).</summary>
    public readonly record struct PanelIndicatorScan(bool PotentialItemPanel, IReadOnlyList<nint> RewardSignatures);

    /// <summary>
    /// Bounded visible-tree text pass used off-thread by the panel scanner. It looks for the same
    /// Ritual/War Spoils/Provisions signature texts as <see cref="ReadRitualRewards"/> and the same
    /// item-panel caption terms as <see cref="UiItemPanelClassifier"/>, without touching item data.
    /// </summary>
    public PanelIndicatorScan ScanPanelIndicators(nint inGameState, int maxNodes = 20000)
    {
        var signatures = new List<nint>();
        var uiRoot = Ptr(inGameState + Poe2.InGameState.UiRoot);
        if (uiRoot == 0) return new(false, signatures);
        const uint visBit = 1u << Poe2.UiElement.FlagVisibleBit;
        var potential = false;
        var queue = new Queue<nint>(); queue.Enqueue(uiRoot);
        var visited = new HashSet<nint>();
        while (queue.Count > 0 && visited.Count < maxNodes)
        {
            var el = queue.Dequeue();
            if (el == 0 || !visited.Add(el)) continue;
            var visible = _reader.TryReadStruct<uint>(el + Poe2.UiElement.Flags, out var flags) && (flags & visBit) != 0;
            if (!visible && el != uiRoot) continue;
            EnqueueChildren(el, queue);
            var text = ReadStdWString(el + Poe2.UiElement.Text).Trim();
            if (text.Length is 0 or > 80) continue;
            if (!potential && UiItemPanelClassifier.IsPotentialPanelLabel(text, includeInventory: true))
                potential = true;
            if (signatures.Count < 8 && IsRewardWindowSignature(text))
                signatures.Add(el);
        }
        return new(potential, signatures);
    }

    /// <summary>Fast live check for a cached panel/signature element: self pointer, own visibility
    /// bit on the whole parent chain, and bounded depth (no tree walk).</summary>
    public bool IsUiElementLive(nint element, int maxDepth = 32)
    {
        if (element == 0 || Ptr(element + Poe2.UiElement.Self) != element) return false;
        var cur = element;
        for (var depth = 0; cur != 0 && depth < maxDepth; depth++)
        {
            if (!_reader.TryReadStruct<uint>(cur + Poe2.UiElement.Flags, out var flags) ||
                (flags & (1u << Poe2.UiElement.FlagVisibleBit)) == 0) return false;
            var parent = Ptr(cur + Poe2.UiElement.Parent);
            if (parent == cur) return true;
            cur = parent;
        }
        return cur == 0;
    }

    /// <summary>Validate a cached Ritual/War Spoils/Provisions signature text element via the
    /// existing adaptive signature matcher.</summary>
    public bool IsRewardPanelSignatureLive(nint element)
    {
        if (!IsUiElementLive(element)) return false;
        return IsRewardWindowSignature(ReadStdWString(element + Poe2.UiElement.Text).Trim());
    }
}
