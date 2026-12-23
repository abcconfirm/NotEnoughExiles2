using NotEnoughExiles2.Core.Game;

namespace NotEnoughExiles2.Overlay.Config;

/// <summary>Opt-in life warning and buff bar (display and sound only, default off). Never sends input.</summary>
public sealed record CharacterSettings
{
    public const int MaxWatched = 20;

    public bool Enabled { get; init; }
    public bool LowLife { get; init; } = true;
    public int LowLifePercent { get; init; } = 35;
    public bool BuffBar { get; init; }
    public bool BuffExpiry { get; init; }            // speak when a watched buff runs out in a map
    public IReadOnlyList<string> Watchlist { get; init; } = [];

    public CharacterSettings Sanitized() => this with
    {
        LowLifePercent = Math.Clamp(LowLifePercent, 5, 90),
        Watchlist = (Watchlist ?? []).Select(key => key?.Trim() ?? "").Where(Poe2Live.IsBuffKey)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxWatched).ToArray(),
    };
}
