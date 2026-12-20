using POE2Radar.Core;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Pricing;

namespace POE2Radar.Overlay.Items;

/// <summary>Optional, independent UI reader. The ordinary radar world and render loops never wait for a scan.</summary>
internal sealed class ItemPanelScanner : IDisposable
{
    private sealed record Frame(nint Area, ItemHighlightSettings Settings, WaystoneAnalyzerSettings WaystoneSettings,
        long ReadAt, float Width, float Height, IReadOnlyList<ItemSlotHighlight> Marks, StashValueSettings ValuationSettings,
        IReadOnlyList<StashValuation.PanelResult> Values);

    private readonly Poe2Live _reader;
    private readonly CancellationTokenSource _stop = new();
    private Task? _scan;
    private volatile Frame? _frame;
    private long _nextScan;
    private Frame? _renderFrame;
    private long _nextValidation;
    private IReadOnlyList<ItemSlotHighlight> _visible = [];
    private Frame? _valueFrame;
    private long _nextValueValidation;
    private volatile StashValueSnapshot _visibleValues = StashValueSnapshot.Empty;
    private volatile WaystoneSnapshot _waystones = WaystoneSnapshot.Empty;
    private nint _waystoneArea;

    public ItemPanelScanner(ProcessHandle process, nint gameStateSlot) =>
        _reader = new Poe2Live(new MemoryReader(process), gameStateSlot);

    // World thread. Single flight; a slow UI scan cannot stack up pending work.
    public void Update(nint area, float width, float height, ItemHighlightSettings settings,
        StashValueSettings valuation, WaystoneAnalyzerSettings waystone, PriceBook prices, int minQuantity)
    {
        var highlight = settings.Enabled && (settings.HighlightNpc || settings.HighlightStash);
        var value = valuation.Enabled && prices.IsLoaded;
        var waystoneOn = waystone.Enabled;
        if (!waystoneOn) _waystones = WaystoneSnapshot.Empty;
        if (_waystoneArea != area) { _waystoneArea = area; _waystones = WaystoneSnapshot.Empty; }
        if (!highlight && !value && !waystoneOn) { _frame = null; return; }
        var now = Environment.TickCount64;
        if (now < _nextScan || _scan is { IsCompleted: false }) return;
        _nextScan = now + 800;
        var ct = _stop.Token;
        _scan = Task.Run(() =>
        {
            try
            {
                if (ct.IsCancellationRequested || !_reader.TryResolve(out var state, out var currentArea, out _) || currentArea != area) return;
                var scan = _reader.ScanOpenItemPanels(state, width, height, value, value && valuation.IncludeInventory,
                    highlight || waystoneOn, ct);
                var marks = new List<ItemSlotHighlight>();
                var waystoneRows = new List<WaystoneMatchRow>();
                var seenWaystones = new HashSet<nint>();
                foreach (var slot in scan.Slots)
                {
                    if (slot.Panel == UiItemPanelKind.Inventory) continue;
                    if (waystoneOn && slot.InViewport && seenWaystones.Add(slot.Item.ItemAddr))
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
                            if (marks.Count >= 64) break;
                            continue;
                        }
                    }
                    if (!highlight) continue;
                    if (ItemHighlightEvaluator.Evaluate(slot.Item, slot.Panel, settings) is not { } highlightMatch) continue;
                    marks.Add(new(slot.Element, slot.Item.ItemAddr, slot.X, slot.Y, slot.W, slot.H, highlightMatch.Badge, highlightMatch.Color));
                    if (marks.Count >= 64) break;
                }
                var values = value ? StashValuation.Build(scan, valuation,
                    item => item.Rarity == Poe2Live.Rarity.Unique ? prices.TryByArt(item.Art, item.BaseName) :
                        item.BaseName is { Length: > 0 } name ? prices.TryByName(name) : null,
                    prices.Format, minQuantity) : [];
                if (!ct.IsCancellationRequested)
                {
                    _waystones = waystoneOn ? new WaystoneSnapshot(waystoneRows, scan.Complete) : WaystoneSnapshot.Empty;
                    _frame = new(area, settings, waystone, Environment.TickCount64, width, height, marks, valuation, values);
                }
            }
            catch (Exception ex) { _frame = null; _waystones = WaystoneSnapshot.Empty; Console.Error.WriteLine($"Item panel read failed: {ex.Message}"); }
        });
    }

    public WaystoneSnapshot CurrentWaystones =>
        _frame is { } frame && Environment.TickCount64 - frame.ReadAt <= 1500 ? _waystones : WaystoneSnapshot.Empty;

    /// <summary>Validate representative slots at a bounded cadence; rescan all values off-thread.</summary>
    public StashValueSnapshot VisibleValues(Poe2Live reader, nint area, float width, float height, StashValueSettings settings)
    {
        var frame = _frame;
        var now = Environment.TickCount64;
        if (!settings.Enabled || frame == null || frame.Area != area || !ReferenceEquals(frame.ValuationSettings, settings) ||
            now - frame.ReadAt > 1500 || frame.Width != width || frame.Height != height)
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

    public StashValueSnapshot CurrentValues => _frame is { } frame && Environment.TickCount64 - frame.ReadAt <= 1500
        ? _visibleValues : StashValueSnapshot.Empty;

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
