using NotEnoughExiles2.Core;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Pricing;

namespace NotEnoughExiles2.Overlay.Items;

/// <summary>Optional, independent UI reader. The ordinary radar world and render loops never wait for a scan.</summary>
internal sealed class ItemPanelScanner : IDisposable
{
    private readonly record struct PanelAnchor(UiItemPanelKind Kind, nint Element);

    private sealed record Frame(nint Area, ItemHighlightSettings Settings, WaystoneAnalyzerSettings WaystoneSettings,
        long ReadAt, float Width, float Height, IReadOnlyList<ItemSlotHighlight> Marks, StashValueSettings ValuationSettings,
        IReadOnlyList<StashValuation.PanelResult> Values, long PriceRevision, IReadOnlyList<PanelAnchor> PanelAnchors,
        IReadOnlyList<nint> RitualAnchors, WaystoneSnapshot Waystones);

    private const int MaxMarks = 144; // a full 12x12 shop tab
    private readonly Poe2Live _reader;
    private readonly CancellationTokenSource _stop = new();
    private Task? _scan;
    private volatile Frame? _frame;
    private long _nextScan;
    private int _rescanRequested;   // world thread: a cached panel anchor closed, rescan promptly
    private long _currentArea;      // world thread: latest area passed to Update (cross-zone API guard)
    private Frame? _renderFrame;
    private long _nextValidation;
    private IReadOnlyList<ItemSlotHighlight> _visible = [];
    private Frame? _valueFrame;
    private long _nextValueValidation;
    private volatile StashValueSnapshot _visibleValues = StashValueSnapshot.Empty;
    private readonly StashTotal _stashTotal = new();

    public ItemPanelScanner(ProcessHandle process, nint gameStateSlot) =>
        _reader = new Poe2Live(new MemoryReader(process), gameStateSlot);

    // World thread. Single flight; a slow UI scan cannot stack up pending work.
    public void Update(nint area, float width, float height, ItemHighlightSettings settings,
        StashValueSettings valuation, WaystoneAnalyzerSettings waystone, PriceBook prices, int minQuantity)
    {
        var highlight = settings.Enabled && (settings.HighlightNpc || settings.HighlightStash || settings.HighlightMerchant);
        var value = valuation.Enabled && prices.IsLoaded;
        var waystoneOn = waystone.Enabled;
        var items = highlight || value || waystoneOn;
        Volatile.Write(ref _currentArea, area);
        var now = Environment.TickCount64;
        if (Volatile.Read(ref _rescanRequested) != 0 && _scan is not { IsCompleted: false })
        {
            Interlocked.Exchange(ref _rescanRequested, 0);
            _nextScan = 0;
        }
        if (now < _nextScan || _scan is { IsCompleted: false }) return;
        // Map-panel signals run even with every item feature off; item scans never depend on the text indicator pass.
        _nextScan = now + (items ? 800 : 700);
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
                var waystoneRows = new List<WaystoneMatchRow>();
                IReadOnlyList<StashValuation.PanelResult> values = [];
                var priceRevision = prices.Revision;
                var priceLeague = prices.League;
                var waystones = waystoneOn ? new WaystoneSnapshot([], true) : WaystoneSnapshot.Empty;
                if (MapPanelPolicy.ShouldScanOpenPanels(items, indicators.PotentialItemPanel))
                {
                    var scan = _reader.ScanOpenItemPanels(state, width, height, value, true, highlight || waystoneOn, ct,
                        shopTabs: highlight && settings.HighlightMerchant);
                    foreach (var slot in scan.Slots)
                        if (slot.Panel != UiItemPanelKind.Unknown && slot.InViewport &&
                            !panelAnchors.Any(a => a.Kind == slot.Panel))
                            panelAnchors.Add(new(slot.Panel, slot.Element));
                    var seenWaystones = new HashSet<nint>();
                    foreach (var slot in scan.Slots)
                    {
                        if (slot.Panel == UiItemPanelKind.Inventory) continue;
                        if (waystoneOn && slot.InViewport && slot.Panel != UiItemPanelKind.Unknown &&
                            seenWaystones.Add(slot.Item.ItemAddr))
                        {
                            var analysis = WaystoneAnalyzer.Analyze(slot.Item);
                            if (analysis.Kind != WaystoneTabletAnalyzer.UnknownKind &&
                                WaystoneAnalyzer.Match(analysis, waystone, slot.Panel) is { } match)
                            {
                                string? estimate = null;
                                var p = slot.Item.Rarity == Poe2Live.Rarity.Unique
                                    ? prices.TryByArt(slot.Item.Art, slot.Item.BaseName)
                                    : slot.Item.BaseName is { Length: > 0 } baseName ? prices.TryByName(baseName) : null;
                                if (p is { } price && double.IsFinite(price.Exalted) && price.Exalted > 0)
                                    estimate = prices.Format(price.Exalted) + (price.LowConfidence(minQuantity) ? " ?" : "");
                                marks.Add(new(slot.Element, slot.Item.ItemAddr, slot.X, slot.Y, slot.W, slot.H, match.Badge, match.Color));
                                if (waystoneRows.Count < 64)
                                    waystoneRows.Add(new WaystoneMatchRow(slot.Panel.ToString(), analysis, match.Profile.Name,
                                        match.Badge, match.Color, estimate));
                                if (marks.Count >= MaxMarks) break;
                                continue;
                            }
                        }
                        if (!highlight) continue;
                        if (ItemHighlightEvaluator.Evaluate(slot.Item, slot.Panel, settings) is not { } highlightMatch) continue;
                        marks.Add(new(slot.Element, slot.Item.ItemAddr, slot.X, slot.Y, slot.W, slot.H, highlightMatch.Badge, highlightMatch.Color));
                        if (marks.Count >= MaxMarks) break;
                    }
                    if (highlight)
                        foreach (var tab in scan.ShopTabs ?? [])
                            if (ItemHighlightEvaluator.EvaluateTab(tab.Items, settings) is { } tabMatch)
                                marks.Add(new(tab.Button, tab.Page, tab.X, tab.Y, tab.W, tab.H, tabMatch.Badge, tabMatch.Color) { ShopTab = true });
                    if (value)
                    {
                        Func<Poe2Live.ItemDetails, PriceResult?> priceOf = item =>
                            item.Rarity == Poe2Live.Rarity.Unique ? prices.TryByArt(item.Art, item.BaseName) :
                            item.BaseName is { Length: > 0 } name ? prices.TryByName(name) : null;
                        values = StashValuation.Build(scan, valuation, priceOf, prices.Format, minQuantity, prices.ExPerDivine);
                        if (valuation.ShowSeenTotal)
                        {
                            _stashTotal.Update(scan, priceOf, area, priceRevision, priceLeague);
                            if (_stashTotal.Tabs >= 2)
                            {
                                var amount = prices.Format(_stashTotal.Exalted);
                                var seen = amount.Length > 0
                                    ? $"Seen tabs: {_stashTotal.Tabs} · {amount}"
                                    : $"Seen tabs: {_stashTotal.Tabs}";
                                values = values.Select(v => v.Panel.Panel == UiItemPanelKind.Stash
                                    ? v with { Panel = v.Panel with { SeenTotal = seen } }
                                    : v).ToArray();
                            }
                        }
                    }
                    if (waystoneOn) waystones = new WaystoneSnapshot(waystoneRows, scan.Complete);
                }
                if (!ct.IsCancellationRequested)
                    _frame = new(area, settings, waystone, Environment.TickCount64, width, height, marks, valuation, values,
                        priceRevision, panelAnchors, indicators.RewardSignatures, waystones);
            }
            catch (Exception ex) { _frame = null; Console.Error.WriteLine($"Item panel read failed: {ex.Message}"); }
        });
    }

    /// <summary>Validate the background scan's cached panel anchors against live UI visibility.
    /// A closed panel/ancestor fails immediately on the next world tick (no wait for the next scan).</summary>
    public GamePanelKind OpenPanels(Poe2Live reader, nint inGameState, nint area, float width, float height)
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
                    UiItemPanelKind.Npc or UiItemPanelKind.Merchant => GamePanelKind.Vendor,
                    _ => GamePanelKind.None,
                };
            else staleAnchor = true;
        if ((kind & GamePanelKind.RitualRewards) == 0)
        {
            var liveSignature = false;
            foreach (var el in frame.RitualAnchors)
                if (reader.IsRewardPanelSignatureLive(el, inGameState))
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

    public WaystoneSnapshot CurrentWaystones(long priceRevision, WaystoneAnalyzerSettings waystone) =>
        _frame is { } frame && waystone.Enabled && ReferenceEquals(frame.WaystoneSettings, waystone) &&
        frame.Area == (nint)Volatile.Read(ref _currentArea) && frame.PriceRevision == priceRevision &&
        Environment.TickCount64 - frame.ReadAt <= 1500 ? frame.Waystones : WaystoneSnapshot.Empty;

    // Render thread. Validate cached slots and their current screen geometry at a limited cadence.
    public IReadOnlyList<ItemSlotHighlight> Visible(Poe2Live renderReader, nint area, float width, float height,
        ItemHighlightSettings settings, WaystoneAnalyzerSettings waystone)
    {
        var frame = _frame;
        var now = Environment.TickCount64;
        if ((!settings.Enabled && !waystone.Enabled) || frame == null || frame.Area != area ||
            !ReferenceEquals(frame.Settings, settings) || !ReferenceEquals(frame.WaystoneSettings, waystone) ||
            now - frame.ReadAt > 1500 || frame.Width != width || frame.Height != height) return [];
        if (ReferenceEquals(frame, _renderFrame) && now < _nextValidation) return _visible;
        _renderFrame = frame;
        _nextValidation = now + 120;
        var visible = new List<ItemSlotHighlight>();
        foreach (var mark in frame.Marks)
            if (mark.ShopTab)
            {
                if (renderReader.TryShopTabRect(mark.Element, mark.Item, width, height, out var tx, out var ty, out var tw, out var th))
                    visible.Add(mark with { X = tx, Y = ty, W = tw, H = th });
            }
            else if (renderReader.ItemSlotStillVisible(mark.Element, mark.Item) &&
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
