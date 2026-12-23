using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NotEnoughExiles2.Core.Game;

namespace NotEnoughExiles2.Overlay.Pricing;

/// <summary>One standout roll as a trade filter. <see cref="Templates"/> are trade stat texts, best match first.</summary>
public sealed record RollFilter(string[] Templates, double Min, double LooseMin);

/// <summary>A unique's roll quality (0..1) and its standout rolls. No filters means the average price applies.</summary>
public sealed record RollProfile(string Name, double Quality, RollFilter[] Filters)
{
    public string Key { get; init; } = Name + "|" + string.Join("|", Filters.Select(f =>
        f.Templates[0] + f.Min.ToString(CultureInfo.InvariantCulture)));
}

/// <summary>Market price of similar rolls. <see cref="Exalted"/> is null when nothing comparable is listed.</summary>
public sealed record RollQuote(double? Exalted, int Listings);

/// <summary>
/// Prices identified uniques by their rolls. poe.ninja only has one average per unique, so this searches the
/// official trade site for instant-buyout listings whose standout rolls are all at least as good, the approach
/// Exiled Exchange 2 uses. Queries run one at a time on a worker, only while a caller keeps asking for them, and
/// stay below the server's published limits.
/// </summary>
public sealed class RollPricer
{
    private const double Standout = 0.8;
    private const int Enough = 3;
    private const string Api = "https://www.pathofexile.com/api/trade2/";
    private static readonly TimeSpan KeepQuote = TimeSpan.FromMinutes(30), KeepFailure = TimeSpan.FromMinutes(5),
        KeepRequest = TimeSpan.FromSeconds(5);
    // Server: 5/10s, 15/60s, 30/300s, 600/6h per IP. Leaves room for the user's own trade searches.
    private static readonly (int Max, int Seconds)[] Limits = [(3, 10), (8, 60), (18, 300), (300, 21600)];
    private static readonly Regex Number = new(@"\d+(?:\.\d+)?", RegexOptions.Compiled);
    // A high roll of these is a drawback, so it must not raise the price.
    private static readonly Regex Drawback = new("damage taken|requirement|reduced|less ", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Lazy<Dictionary<string, int[]>> Ranges = new(LoadRanges);

    private readonly Func<string> _league;
    private readonly Func<string, double?> _toExalted;
    private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _send;
    private readonly Func<DateTime> _now;
    private readonly object _gate = new();
    private readonly Dictionary<string, (RollQuote? Quote, DateTime Until)> _quotes = new();
    private readonly List<(string Key, string League, RollProfile Profile, DateTime Seen)> _pending = new();
    private readonly List<DateTime> _searches = new();
    private DateTime _blockedUntil;
    private Dictionary<string, string>? _statIds;
    private bool _running;

    public RollPricer(Func<string> league, Func<string, double?> toExalted,
        Func<HttpRequestMessage, Task<HttpResponseMessage>>? send = null, Func<DateTime>? now = null)
    {
        _league = league;
        _toExalted = toExalted;
        _now = now ?? (() => DateTime.UtcNow);
        if (send == null)
        {
            var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All })
            { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("PriceCheck/1.0");
            send = r => http.SendAsync(r);
        }
        _send = send;
    }

    /// <summary>Roll quality and standout rolls, or null when none of the item's mods can roll.</summary>
    public static RollProfile? Profile(string name, IEnumerable<ItemModRoll> mods)
    {
        var filters = new List<RollFilter>();
        double total = 0;
        var rolled = 0;
        foreach (var (id, values) in mods)
        {
            if (!Ranges.Value.TryGetValue(id, out var range) || values.Length * 2 < range.Length) continue;
            var stats = range.Length / 2;
            double sum = 0;
            var varying = 0;
            for (var i = 0; i < stats; i++)
                if (range[2 * i] < range[2 * i + 1])
                {
                    sum += Math.Clamp((values[i] - range[2 * i]) / (double)(range[2 * i + 1] - range[2 * i]), 0, 1);
                    varying++;
                }
            // Same roll, lowered by a share of its range. A perfect roll is only compared with perfect rolls.
            int[] Lowered(double share) => values.Select((v, i) => i >= stats || v >= range[2 * i + 1] && share < 0.2 ? v
                : Math.Max(Math.Min(v, range[2 * i]), (int)Math.Round(v - share * (range[2 * i + 1] - range[2 * i])))).ToArray();
            List<string> Render(int[] v) => ItemModTranslator.Shared.RenderMod(id, v);
            var lines = Render(values);
            var tight = Render(Lowered(0.1));
            var loose = Render(Lowered(0.3));
            var floor = Render(values.Select((v, i) => i < stats ? range[2 * i] : v).ToArray());
            var ceiling = Render(values.Select((v, i) => i < stats ? range[2 * i + 1] : v).ToArray());
            if (new[] { tight, loose, floor, ceiling }.Any(l => l.Count != lines.Count)) continue;
            var usable = new List<RollFilter>();
            for (var i = 0; i < lines.Count; i++)
            {
                var low = Numbers(floor[i]);
                var high = Numbers(ceiling[i]);
                // Skip fixed lines, drawbacks and negated stats, where a higher internal value is worse.
                // Some lines word small numbers differently ("an additional"), so every rendering must match.
                if (new[] { high, Numbers(lines[i]), Numbers(tight[i]), Numbers(loose[i]) }.Any(x => x.Length != low.Length) || low.Sum() >= high.Sum() || lines[i].Contains('-') || Drawback.IsMatch(lines[i])) continue;
                var n = 0;
                var every = Number.Replace(lines[i], "#").Replace("+", "");
                var rolledOnly = Number.Replace(lines[i], m => low[n] != high[n++] ? "#" : m.Value).Replace("+", "");
                var local = ItemModTranslator.Shared.StatIdsFor(id)?.Any(s => s.StartsWith("local_", StringComparison.Ordinal)) == true;
                string[] texts = every == rolledOnly ? [every] : [rolledOnly, every];
                usable.Add(new RollFilter(local ? [.. texts.Select(t => t + " (Local)"), .. texts] : texts,
                    Average(tight[i], low, high), Average(loose[i], low, high)));
            }
            if (usable.Count == 0 || varying == 0) continue;
            var quality = sum / varying;
            total += quality;
            rolled++;
            if (quality >= Standout) filters.AddRange(usable);
        }
        return rolled == 0 ? null : new RollProfile(name, total / rolled, filters.ToArray());
    }

    /// <summary>Whether a search is worth a request. Cheap uniques only qualify when nearly perfect with several
    /// high rolls: one maximum roll on them is common and adds nothing, the full combination can be valuable.</summary>
    public static bool WorthSearching(RollProfile profile, double averageEx, double minAverageEx) =>
        profile.Filters.Length > 0 && (averageEx >= minAverageEx || profile is { Quality: >= 0.9, Filters.Length: >= 2 });

    private static double[] Numbers(string line) =>
        Number.Matches(line).Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();

    // Trade compares two-number lines ("Adds # to #") by their average.
    private static double Average(string line, double[] low, double[] high)
    {
        var numbers = Numbers(line);
        return low.Length == 2 && line.Contains(" to ") && line.StartsWith("Adds", StringComparison.Ordinal)
            ? numbers.Average() : numbers.Where((_, i) => low[i] != high[i]).Average();
    }

    /// <summary>The cached quote, or null while unknown. <paramref name="request"/> queues a search; callers repeat
    /// the call while they still need it, and a search nobody asks for any more is dropped.</summary>
    public RollQuote? Get(RollProfile profile, bool request, bool urgent = false)
    {
        if (profile.Filters.Length == 0) return null;
        var league = _league();
        if (string.IsNullOrWhiteSpace(league)) return null;
        var key = league + "|" + profile.Key;
        lock (_gate)
        {
            if (_quotes.TryGetValue(key, out var known) && known.Until > _now()) return known.Quote;
            if (!request) return null;
            var index = _pending.FindIndex(p => p.Key == key);
            if (index >= 0) _pending.RemoveAt(index);
            _pending.Insert(urgent ? 0 : index >= 0 ? index : _pending.Count, (key, league, profile, _now()));
            if (!_running)
            {
                _running = true;
                _ = Task.Run(RunAsync);
            }
            return null;
        }
    }

    /// <summary>True while a search for this item is waiting or running.</summary>
    public bool IsPending(RollProfile profile)
    {
        lock (_gate) return _pending.Any(p => ReferenceEquals(p.Profile, profile) || p.Profile.Key == profile.Key);
    }

    private async Task RunAsync()
    {
        while (true)
        {
            (string Key, string League, RollProfile Profile, DateTime Seen) next;
            lock (_gate)
            {
                _pending.RemoveAll(p => _now() - p.Seen > KeepRequest);
                if (_pending.Count == 0) { _running = false; return; }
                next = _pending[0];
            }
            if (Wait() > TimeSpan.Zero) { await Task.Delay(250).ConfigureAwait(false); continue; }

            RollQuote? quote = null;
            var keep = KeepFailure;
            try
            {
                quote = await SearchAsync(next.League, next.Profile).ConfigureAwait(false);
                if (quote != null) keep = KeepQuote;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or
                InvalidOperationException or KeyNotFoundException)
            {
                Console.Error.WriteLine($"Roll price check failed: {ex.Message}");
            }
            lock (_gate)
            {
                if (_quotes.Count > 500) _quotes.Clear();
                _quotes[next.Key] = (quote, _now() + keep);
                _pending.RemoveAll(p => p.Key == next.Key);
            }
        }
    }

    private TimeSpan Wait()
    {
        lock (_gate)
        {
            var now = _now();
            var until = _blockedUntil;
            _searches.RemoveAll(t => now - t > TimeSpan.FromSeconds(Limits[^1].Seconds));
            foreach (var (max, seconds) in Limits)
                if (_searches.Count >= max && _searches[^max].AddSeconds(seconds) is var free && free > until) until = free;
            return until - now;
        }
    }

    private async Task<RollQuote?> SearchAsync(string league, RollProfile profile)
    {
        _statIds ??= await LoadStatIdsAsync().ConfigureAwait(false);
        var filters = profile.Filters
            .Select(f => (Id: f.Templates.Select(t => _statIds.GetValueOrDefault(t)).FirstOrDefault(id => id != null), f.Min, f.LooseMin))
            .Where(f => f.Id != null).ToArray();
        if (filters.Length == 0) return null;   // trade has no matching stat: keep the average price

        var (total, body) = await QueryAsync(league, profile.Name, filters.Select(f => (f.Id!, f.Min))).ConfigureAwait(false);
        if (total < Enough && filters.Any(f => f.LooseMin < f.Min))
        {
            var pause = Wait();
            if (pause > TimeSpan.FromSeconds(15)) throw new InvalidOperationException("trade search limit reached");
            if (pause > TimeSpan.Zero) await Task.Delay(pause).ConfigureAwait(false);
            (total, body) = await QueryAsync(league, profile.Name, filters.Select(f => (f.Id!, f.LooseMin))).ConfigureAwait(false);
        }
        if (total == 0) return new RollQuote(null, 0);

        var ids = body.GetProperty("result").EnumerateArray().Take(10).Select(x => x.GetString());
        var fetched = await SendAsync(new HttpRequestMessage(HttpMethod.Get,
            $"{Api}fetch/{string.Join(',', ids)}?query={Uri.EscapeDataString(body.GetProperty("id").GetString()!)}")).ConfigureAwait(false);
        // One price per seller, so a single account cannot set the market.
        var prices = new Dictionary<string, double>();
        foreach (var entry in fetched.GetProperty("result").EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object) continue;
            var listing = entry.GetProperty("listing");
            if (!listing.TryGetProperty("price", out var price) || price.ValueKind != JsonValueKind.Object) continue;
            var ex = price.GetProperty("amount").GetDouble() * _toExalted(price.GetProperty("currency").GetString() ?? "");
            var seller = listing.GetProperty("account").GetProperty("name").GetString() ?? "";
            if (ex is > 0 && (!prices.TryGetValue(seller, out var known) || ex < known)) prices[seller] = ex.Value;
        }
        if (prices.Count == 0) return null;
        var cheapest = prices.Values.Order().Take(5).ToArray();
        return new RollQuote(cheapest[(cheapest.Length - 1) / 2], total);
    }

    private async Task<(int Total, JsonElement Body)> QueryAsync(string league, string name, IEnumerable<(string Id, double Min)> filters)
    {
        lock (_gate) _searches.Add(_now());
        var query = new
        {
            query = new
            {
                status = new { option = "securable" },
                name,
                stats = new[] { new { type = "and", filters = filters.Select(f => new { id = f.Id, value = new { min = f.Min } }).ToArray() } },
                filters = new { trade_filters = new { filters = new { sale_type = new { option = "priced" } } } },
            },
            sort = new { price = "asc" },
        };
        var body = await SendAsync(new HttpRequestMessage(HttpMethod.Post, $"{Api}search/poe2/{Uri.EscapeDataString(league)}")
        {
            Content = new StringContent(JsonSerializer.Serialize(query), Encoding.UTF8, "application/json"),
        }).ConfigureAwait(false);
        return (body.GetProperty("total").GetInt32(), body);
    }

    private async Task<Dictionary<string, string>> LoadStatIdsAsync()
    {
        var body = await SendAsync(new HttpRequestMessage(HttpMethod.Get, Api + "data/stats")).ConfigureAwait(false);
        var ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in body.GetProperty("result").EnumerateArray())
            if (group.GetProperty("id").GetString() == "explicit")
                foreach (var stat in group.GetProperty("entries").EnumerateArray())
                    ids.TryAdd(stat.GetProperty("text").GetString()!.Replace("+", ""), stat.GetProperty("id").GetString()!);
        return ids;
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request)
    {
        using (request)
        using (var response = await _send(request).ConfigureAwait(false))
        {
            ObserveLimits(response);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            return document.RootElement.Clone();
        }
    }

    /// <summary>Pause on Retry-After, and before a server window fills up through the user's own searches.</summary>
    private void ObserveLimits(HttpResponseMessage response)
    {
        string Header(string name) => response.Headers.TryGetValues(name, out var v) ? string.Join(",", v) : "";
        double pause = response.StatusCode == HttpStatusCode.TooManyRequests
            ? response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 300 : 0;
        foreach (var rule in Header("X-Rate-Limit-Rules").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var limits = Header($"X-Rate-Limit-{rule}").Split(',');
            var states = Header($"X-Rate-Limit-{rule}-State").Split(',');
            for (var i = 0; i < Math.Min(limits.Length, states.Length); i++)
            {
                var limit = limits[i].Split(':');
                var state = states[i].Split(':');
                if (limit.Length < 2 || state.Length < 3 || !int.TryParse(limit[0], out var max) || !int.TryParse(limit[1], out var window) ||
                    !int.TryParse(state[0], out var used) || !int.TryParse(state[2], out var penalty)) continue;
                // shortcut: waits up to 10 minutes on the long windows, track their exact reset if that ever matters
                if (penalty > 0) pause = Math.Max(pause, penalty);
                else if (used >= max - 1) pause = Math.Max(pause, Math.Min(window, 600));
            }
        }
        if (pause <= 0) return;
        lock (_gate)
            if (_now().AddSeconds(pause) is var until && until > _blockedUntil) _blockedUntil = until;
    }

    private static Dictionary<string, int[]> LoadRanges()
    {
        var assembly = typeof(ItemModTranslator).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("poe2_unique_rolls.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<Dictionary<string, int[]>>(stream)!;
    }
}
