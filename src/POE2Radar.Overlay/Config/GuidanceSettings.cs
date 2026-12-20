namespace POE2Radar.Overlay.Config;

/// <summary>Opt-in short-lived Guided Play prompts (display only, default off). Never changes routes or sends input.</summary>
public sealed record GuidanceSettings
{
    public bool Enabled { get; init; }
    public bool RitualCompletion { get; init; } = true;
    public bool RitualApproach { get; init; } = true;
}
