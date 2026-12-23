#nullable enable
namespace NotEnoughExiles2.Overlay;

internal sealed record UpdateStatus(string? Latest, bool UpdateAvailable, bool CanInstall,
    bool Dismissed = false, bool Installing = false, bool Failed = false);

// The worker and click handlers serialize transitions. Frames only read immutable snapshots.
internal sealed class UpdateState(bool release, long? restartedAt = null)
{
    private const int IntervalMs = 30 * 60 * 1000;
    private long _nextCheck = restartedAt + IntervalMs ?? 0;
    private bool _checking;
    private volatile UpdateStatus _status = new(restartedAt.HasValue ? $"v{UpdateChecker.Current}" : null, false, false);
    public UpdateStatus Status => _status;
    public UpdateChecker.Manifest? Available { get; private set; }

    public long DelayMs(long now) => Math.Max(0, _nextCheck - now);

    public bool BeginCheck(long now)
    {
        if (_checking || _status.Installing || DelayMs(now) > 0) return false;
        _checking = true;
        _nextCheck = now + IntervalMs;
        _status = _status with { CanInstall = false };
        return true;
    }

    public void FinishCheck(UpdateChecker.Manifest? verified)
    {
        _checking = false;
        if (verified != null && (Available == null || Version.Parse(verified.Version) > Version.Parse(Available.Version)))
        {
            bool newer = Version.Parse(verified.Version) > Version.Parse(UpdateChecker.Current);
            Available = newer ? verified : null;
            _status = new($"v{verified.Version}", newer, release && newer);
        }
        else _status = _status with { CanInstall = release && Available != null };
    }

    public void Dismiss(string latest)
    {
        if (_status.Latest == latest && !_status.Installing)
            _status = _status with { Dismissed = true };
    }

    public bool BeginInstall(string latest)
    {
        if (!_status.CanInstall || _status.Latest != latest) return false;
        _status = _status with { Installing = true, Failed = false, CanInstall = false };
        return true;
    }

    public void InstallFailed() => _status = _status with { Installing = false, Failed = true, CanInstall = release };
}
