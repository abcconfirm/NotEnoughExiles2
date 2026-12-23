using System.Text.Json;

namespace NotEnoughExiles2.Overlay.Grind;

public sealed record GrindHistoryRow(uint Hash, DateTime StartedUtc, string Name, long DurationMs,
    double GroundEx, FarmTotals Farm);

public sealed record GrindStats(int Maps, int SampledMaps, double CollectedEx, double PerMap, double PerHour,
    long Unpriced, long Kills, string? BestName, double BestEx)
{
    internal static GrindStats From(IReadOnlyList<GrindHistoryRow> rows, long? overallMs = null)
    {
        var sampled = rows.Where(r => r.Farm.Sampled).ToArray();
        var total = sampled.Sum(r => r.Farm.CollectedEx);
        var best = sampled.MaxBy(r => r.Farm.CollectedEx);
        var ms = overallMs ?? rows.Sum(r => r.DurationMs);
        return new(rows.Count, sampled.Length, total, sampled.Length > 0 ? total / sampled.Length : 0,
            ms > 0 ? total * 3_600_000 / ms : 0, sampled.Sum(r => r.Farm.Unpriced),
            rows.Sum(r => (long)r.Farm.Kills.Total), best?.Name, best?.Farm.CollectedEx ?? 0);
    }
}

// Owned by MapGrindTracker under its lock. Only map summaries cross the persistence boundary.
internal sealed class GrindHistory
{
    private const int Limit = 500;
    private readonly string? _path;
    private readonly List<GrindHistoryRow> _rows = [];
    private bool _dirty;
    public bool SaveFailed { get; private set; }

    public GrindHistory(string? path)
    {
        if (path == null) return;
        try
        {
            if (File.Exists(path))
            {
                if (new FileInfo(path).Length > 4_000_000) throw new JsonException();
                var rows = JsonSerializer.Deserialize<GrindHistoryRow[]>(File.ReadAllBytes(path),
                    new JsonSerializerOptions { RespectRequiredConstructorParameters = true }) ?? throw new JsonException();
                if (rows.Any(r => r == null || string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 256 ||
                    r.StartedUtc == default || r.DurationMs is < 0 or > 100_000_000_000 ||
                    r.Farm.Unpriced is < 0 or > 1_000_000_000_000 || Math.Abs(r.Farm.CollectedEx) > 1e20 ||
                    r.GroundEx is < 0 or > 1e20 || r.Farm.Kills is { Normal: < 0 } or { Magic: < 0 } or { Rare: < 0 } or { Unique: < 0 }))
                    throw new JsonException();
                _rows.AddRange(rows.DistinctBy(r => (r.Hash, r.StartedUtc)).Take(Limit));
            }
            _path = path;
        }
        catch (JsonException)
        {
            try
            {
                File.Move(path, $"{path}.{Guid.NewGuid():N}.corrupt");
                _path = path;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { SaveFailed = true; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { SaveFailed = true; }
    }

    public DateTime NewStart(uint hash)
    {
        // Reset and re-entry can occur within the same wall-clock tick.
        var start = DateTime.UtcNow;
        while (_rows.Any(r => r.Hash == hash && r.StartedUtc == start)) start = start.AddTicks(1);
        return start;
    }

    public GrindHistoryRow[] Snapshot() => _rows.ToArray();

    public void Record(GrindHistoryRow row, bool refreshOnly = false)
    {
        int index = _rows.FindIndex(r => r.Hash == row.Hash && r.StartedUtc == row.StartedUtc);
        if (refreshOnly)
        {
            if (index < 0 || _rows[index] == row) return;
            _rows[index] = row;
        }
        else
        {
            if (index >= 0) _rows.RemoveAt(index);
            _rows.Insert(0, row);
            if (_rows.Count > Limit) _rows.RemoveAt(Limit);
        }
        _dirty = true;
    }

    public bool Clear()
    {
        _rows.Clear();
        _dirty = true;
        Save();
        return !SaveFailed;
    }

    public void Save()
    {
        if (!_dirty || _path == null) return;
        var temp = $"{_path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(_rows));
            File.Move(temp, _path, overwrite: true);
            _dirty = SaveFailed = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveFailed = true;
            try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
