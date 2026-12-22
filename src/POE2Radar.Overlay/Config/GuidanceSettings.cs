namespace POE2Radar.Overlay.Config;

/// <summary>Opt-in short-lived Guided Play prompts (display only, default off). Never changes routes or sends input.</summary>
public sealed record GuidanceSettings
{
    public bool Enabled { get; init; }
    public bool RitualCompletion { get; init; } = true;
    public bool RitualApproach { get; init; } = true;
    public bool BossDefeated { get; init; } = true;
    public bool ValuableDrops { get; init; } = true;
    public double LootMinEx { get; init; } = 30;     // announce drops worth at least this many Exalted
    public bool Voice { get; init; } = true;         // also speak every prompt
    public int VoiceVolume { get; init; } = 80;
}
