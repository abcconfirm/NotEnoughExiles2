using POE2Radar.Core.Game;
using POE2Radar.Overlay.Items;

namespace POE2Radar.Overlay;

/// <summary>
/// Combines the existing trusted panel readers into one world-thread panel-open state:
/// item-panel/Ritual anchors from <see cref="ItemPanelScanner"/>, the existing Runeforge panel
/// probe, and the existing structural Currency Exchange panel with a cached fast visibility check.
/// Cached panel elements are validated live each tick; discovery probes are throttled and reuse
/// same-tick observations from the feature readers instead of reading the panel twice.
/// </summary>
internal sealed class GamePanelMonitor
{
    private const int ProbeIntervalMs = 250;

    private readonly Poe2Live _live;
    private readonly Poe2Runeforge _runeforge;
    private readonly Poe2CurrencyExchange _exchange;
    private nint _area;
    private nint _runeforgePanel;
    private nint _exchangePanel;
    private long _nextRuneforgeProbe;
    private long _nextExchangeProbe;

    public GamePanelMonitor(Poe2Live live, Poe2Runeforge runeforge, Poe2CurrencyExchange exchange)
    {
        _live = live;
        _runeforge = runeforge;
        _exchange = exchange;
    }

    public GamePanelKind Update(nint inGameState, nint areaInstance, float winW, float winH,
        ItemPanelScanner items, bool runeforgeReadThisTick,
        bool exchangeReadThisTick = false, nint exchangePanelThisTick = 0)
    {
        if (areaInstance != _area)
        {
            _area = areaInstance;
            _runeforgePanel = 0;
            _exchangePanel = 0;
            _nextRuneforgeProbe = 0;
            _nextExchangeProbe = 0;
        }
        var kind = items.OpenPanels(_live, areaInstance, winW, winH);
        var now = Environment.TickCount64;

        // Runeforge: reuse the read already done by UpdateRuneforge this tick when present;
        // otherwise fast-validate the cached panel and only probe on a throttle.
        if (runeforgeReadThisTick)
        {
            _runeforgePanel = _runeforge.PanelAddr;
        }
        else if (_runeforgePanel != 0 && !_live.IsUiElementLive(_runeforgePanel))
        {
            _runeforgePanel = 0;
        }
        if (!runeforgeReadThisTick && _runeforgePanel == 0 && now >= _nextRuneforgeProbe)
        {
            _nextRuneforgeProbe = now + ProbeIntervalMs;
            _runeforge.ReadRewards(inGameState, winW, winH);
            _runeforgePanel = _runeforge.PanelAddr;
        }
        if (_runeforgePanel != 0) kind |= GamePanelKind.Runeforge;

        // Currency Exchange: reuse UpdateCurrencyExchange's same-tick read when it ran; otherwise
        // fast-validate the cached panel element and keep the throttled structural probe.
        if (_exchangePanel != 0)
        {
            if (_live.IsUiElementLive(_exchangePanel)) kind |= GamePanelKind.CurrencyExchange;
            else _exchangePanel = 0;
        }
        if (_exchangePanel == 0)
        {
            if (exchangeReadThisTick)
            {
                _nextExchangeProbe = now + ProbeIntervalMs;
                if (exchangePanelThisTick != 0)
                {
                    _exchangePanel = exchangePanelThisTick;
                    kind |= GamePanelKind.CurrencyExchange;
                }
            }
            else if (now >= _nextExchangeProbe)
            {
                _nextExchangeProbe = now + ProbeIntervalMs;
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
