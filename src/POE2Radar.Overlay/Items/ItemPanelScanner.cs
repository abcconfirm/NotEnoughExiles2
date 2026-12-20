using POE2Radar.Core;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Pricing;

namespace POE2Radar.Overlay.Items;

/// <summary>Optional, independent UI reader. The ordinary radar world and render loops never wait for a scan.</summary>
internal sealed class ItemPanelScanner : IDisposable
{
    private readonly record struct PanelAnchor(UiItemPanelKind Kind, nint Element);

    private sealed record Frame(nint Area, ItemHighlightSettings Settings, long ReadAt, float Width, float Height,
        IReadOnlyList<ItemSlotHighlight> Marks, StashValueSettings ValuationSettings, IReadOnlyList<StashValuation.PanelResult> Values,
        long PriceRevision, IReadOnlyList<PanelAnchor> PanelAnchors, IReadOnlyList<nint> RitualAnchors);

    private readonly Poe2Live _reader;
    private readonly CancellationTokenSource _stop = new();
    private Task? _scan;
    private volatile Frame? _frame;
    private long _nextScan;
    private int _rescanRequested;   // world thread: a cached panel anchor closed, rescan promptly
    private Frame? _renderFrame;
    private long _nextValidation;
    private IReadOnlyList<ItemSlotHighlight> _visible = [];
    private Frame? _valueFrame;
    private long _nextValueValidation;
    private volatile StashValueSnapshot _visibleValues = StashValueSnapshot.Empty;

    public ItemPanelScanner(ProcessHandle process, nint gameStateSlot) =>
        _reader = new Poe2Live(new MemoryReader(process), gameStateSlot);

    // World thread. Single flight; a slow UI scan cannot stack up pending work.
    public void Update(nint area, float width, float height, ItemHighlightSettings settings,
        StashValueSettings valuation, PriceBook prices, int minQuantity)
    {
        var highlight = settings.Enabled && (settings.HighlightNpc || settings.HighlightStash);
        var value = valuation.Enabled && prices.IsLoaded;
        var now = Environment.TickCount64;
        if (Volatile.Read(ref _rescanRequested) != 0 && _scan is not { IsCompleted: false })
        {
            Interlocked.Exchange(ref _rescanRequested, 0);
            _nextScan = 0;
        }
        if (now < _nextScan || _scan is { IsCompleted: false }) return;
        _nextScan = now + (highlight || value ? 800 : 700);
        var ct = _stop.Token;
        _scan = Task.Run(() =>
        {
            try
            {
                if (ct.IsCancellationRequested || !_reader.TryResolve(out var state, out var currentArea, out _) || currentArea != area) return;
                // One bounded text pass drives both the map-panel signals and the optional item features.
                var indicators = _reader.ScanPanelIndicators(state);
                var panelAnchors = new List<PanelAnchor>();
                var marks = new List<ItemSlotHighlight>();
                IReadOnlyList<StashValuation.PanelResult> values = [];
                var priceRevision = prices.Revision;
                if (indicators.PotentialItemPanel)
                {
                    var scan = _reader.ScanOpenItemPanels(state, width, height, value, true, highlight, ct);
                    foreach (var slot in scan.Slots)
                    {
                        if (slot.Panel != UiItemPanelKind.Unknown && slot.InViewport &&
                            !panelAnchors.Any(a => a.Kind == slot.Panel))
                            panelAnchors.Add(new(slot.Panel, slot.Element));
                        if (!highlight || slot.Panel == UiItemPanelKind.Inventory) continue;
                        if (ItemHighlightEvaluator.Evaluate(slot.Item, slot.Panel, settings) is not { } match) continue;
                        marks.Add(new(slot.Element, slot.Item.ItemAddr, slot.X, slot.Y, slot.W, slot.H, match.Badge, match.Color));
                        if (marks.Count >= 64) break;
                    }
                    if (value)
                        values = StashValuation.Build(scan, valuation,
                            item => item.Rarity == Poe2Live.Rarity.Unique ? prices.TryByArt(item.Art, item.BaseName) :
                                item.BaseName is { Length: > 0 } name ? prices.TryByName(name) : null,
                            prices.Format, minQuantity);
                }
                if (!ct.IsCancellationRequested)
                    _frame = new(area, settings, Environment.TickCount64, width, height, marks, valuation, values,
                        priceRevision, panelAnchors, indicators.RewardSignatures);
            }
            catch (Exception ex) { _frame = null; Console.Error.WriteLine($"Item panel read failed: {ex.Message}"); }
        });
    }

    /// <summary>Validate the background scan's cached panel anchors against live UI visibility.
    /// A closed panel/ancestor fails immediately on the next world tick (no wait for the next scan).</summary>
    public GamePanelKind OpenPanels(Poe2Live reader, nint area, float width, float height)
    {
        var frame = _frame;
        var now = Environment.TickCount64;
        if (frame == null) return GamePanelKind.None;
        if (frame.Area != area || frame.Width != width || frame.Height != height ||
            now - frame.ReadAt > 2000)
        {
            Volatile.Write(ref _rescanRequested, 1);
            return GamePanelKind.None;
        }
        var kind = GamePanelKind.None;
        var staleAnchor = false;
        foreach (var anchor in frame.PanelAnchors)
            if (reader.IsUiElementLive(anchor.Element))
                kind |= anchor.Kind switch
                {
                    UiItemPanelKind.Inventory => GamePanelKind.Inventory,
                    UiItemPanelKind.Stash => GamePanelKind.Stash,
                    UiItemPanelKind.Npc => GamePanelKind.Vendor,
                    _ => GamePanelKind.None,
                };
            else staleAnchor = true;
        if ((kind & GamePanelKind.RitualRewards) == 0)
        {
            var liveSignature = false;
            foreach (var el in frame.RitualAnchors)
                if (reader.IsRewardPanelSignatureLive(el))
                {
                    kind |= GamePanelKind.RitualRewards;
                    liveSignature = true;
                    break;
                }
            if (!liveSignature && frame.RitualAnchors.Count > 0) staleAnchor = true;
        }
        if (staleAnchor) Volatile.Write(ref _rescanRequested, 1);
        return kind;
    }

    /// <summary>Validate representative slots at a bounded cadence; rescan all values off-thread.</summary>
    public StashValueSnapshot VisibleValues(Poe2Live reader, nint area, float width, float height, StashValueSettings settings,
        long priceRevision)
    {
        var frame = _frame;
        var now = Environment.TickCount64;
        if (!settings.Enabled || frame == null || frame.Area != area || frame.PriceRevision != priceRevision ||
            !ReferenceEquals(frame.ValuationSettings, settings) || now - frame.ReadAt > 1500 ||
            frame.Width != width || frame.Height != height)
        {
            _valueFrame = null;
            return _visibleValues = StashValueSnapshot.Empty;
        }
        if (ReferenceEquals(frame, _valueFrame) && now < _nextValueValidation) return _visibleValues;
        _valueFrame = frame;
        _nextValueValidation = now + 200;
        bool StillVisible(Poe2Live.UiItemSlot slot) => reader.ItemSlotStillVisible(slot.Element, slot.Item.ItemAddr) &&
            reader.TryUiElementRect(slot.Element, width, height, out var x, out var y, out var w, out var h) &&
            MathF.Abs(x - slot.X) < 2f && MathF.Abs(y - slot.Y) < 2f && MathF.Abs(w - slot.W) < 2f && MathF.Abs(h - slot.H) < 2f;
        var visible = frame.Values.Where(result => StillVisible(result.First) && StillVisible(result.Last)).ToArray();
        return _visibleValues = new(visible.SelectMany(v => v.Labels).ToArray(), visible.Select(v => v.Panel).ToArray());
    }

    public StashValueSnapshot CurrentValues(long priceRevision) => _frame is { } frame && frame.PriceRevision == priceRevision &&
        Environment.TickCount64 - frame.ReadAt <= 1500 ? _visibleValues : StashValueSnapshot.Empty;

    // Render thread. Validate cached slots and their current screen geometry at a limited cadence.
    public IReadOnlyList<ItemSlotHighlight> Visible(Poe2Live renderReader, nint area, float width, float height, ItemHighlightSettings settings)
    {
        var frame = _frame;
        var now = Environment.TickCount64;
        if (!settings.Enabled || frame == null || frame.Area != area || !ReferenceEquals(frame.Settings, settings) ||
            now - frame.ReadAt > 1500 || frame.Width != width || frame.Height != height) return [];
        if (ReferenceEquals(frame, _renderFrame) && now < _nextValidation) return _visible;
        _renderFrame = frame;
        _nextValidation = now + 120;
        var visible = new List<ItemSlotHighlight>();
        foreach (var mark in frame.Marks)
            if (renderReader.ItemSlotStillVisible(mark.Element, mark.Item) &&
                renderReader.TryUiElementRect(mark.Element, width, height, out var x, out var y, out var w, out var h) &&
                float.IsFinite(w) && float.IsFinite(h) && w > 2 && h > 2 && x >= 0 && y >= 0 && x + w <= width && y + h <= height)
                visible.Add(mark with { X = x, Y = y, W = w, H = h });
        return _visible = visible;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _scan?.Wait(500);
        _stop.Dispose();
    }
}
