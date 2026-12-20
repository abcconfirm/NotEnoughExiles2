using POE2Radar.Core.Game;
using POE2Radar.Overlay.Items;

namespace POE2Radar.Overlay;

/// <summary>
/// Combines the existing trusted panel readers into one world-thread panel-open state:
/// item-panel/Ritual anchors from <see cref="ItemPanelScanner"/>, the existing Runeforge panel
/// probe, and the existing structural Currency Exchange panel with a cached fast visibility check.
/// </summary>
internal sealed class GamePanelMonitor
{
    private readonly Poe2Live _live;
    private readonly Poe2Runeforge _runeforge;
    private readonly Poe2CurrencyExchange _exchange;
    private nint _area;
    private nint _exchangePanel;
    private long _nextExchangeProbe;

    public GamePanelMonitor(Poe2Live live, Poe2Runeforge runeforge, Poe2CurrencyExchange exchange)
    {
        _live = live;
        _runeforge = runeforge;
        _exchange = exchange;
    }

    public GamePanelKind Update(nint inGameState, nint areaInstance, float winW, float winH,
        ItemPanelScanner items, bool runeforgeReadThisTick)
    {
        if (areaInstance != _area)
        {
            _area = areaInstance;
            _exchangePanel = 0;
            _nextExchangeProbe = 0;
        }
        var kind = items.OpenPanels(_live, areaInstance, winW, winH);

        // Existing validated panel probes. Runeforge is already refreshed when pricing called it
        // this tick; Exchange keeps its cached panel element and is fast-validated every tick so
        // closing clears immediately.
        if (!runeforgeReadThisTick) _runeforge.ReadRewards(inGameState, winW, winH);
        if (_runeforge.PanelOpen) kind |= GamePanelKind.Runeforge;

        if (_exchangePanel != 0)
        {
            if (_live.IsUiElementLive(_exchangePanel)) kind |= GamePanelKind.CurrencyExchange;
            else _exchangePanel = 0;
        }
        if (_exchangePanel == 0)
        {
            var now = Environment.TickCount64;
            if (now >= _nextExchangeProbe)
            {
                _nextExchangeProbe = now + 250;
                var book = _exchange.Read(inGameState);
                if (book.Open && book.PanelAddr != 0)
                {
                    _exchangePanel = book.PanelAddr;
                    kind |= GamePanelKind.CurrencyExchange;
                }
            }
        }
        return kind;
    }
}
