namespace NotEnoughExiles2.Overlay.Config;

/// <summary>Opt-in short-lived Guided Play prompts (display only, default off). Never changes routes or sends input.</summary>
public sealed record GuidanceSettings
{
    public bool Enabled { get; init; }
    public bool RitualCompletion { get; init; } = true;
    public bool RitualApproach { get; init; } = true;
    public bool BossDefeated { get; init; } = true;
    public bool MapDone { get; init; } = true;
    public bool RitualRange { get; init; } = true;   // circle on the ground plus a warning when leaving it
    public float RitualRangeMetres { get; init; } = 3;
    public bool SpiritGuide { get; init; } = true;   // blue spirits in the Crux of Nothingness maze
    public bool ValuableDrops { get; init; } = true;
    public double LootMinEx { get; init; } = 30;     // announce drops worth at least this many Exalted
    public bool Voice { get; init; } = true;         // also speak every prompt
    public int VoiceVolume { get; init; } = 80;
}
