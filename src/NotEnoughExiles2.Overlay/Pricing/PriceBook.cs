using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using NotEnoughExiles2.Core.Game;

namespace NotEnoughExiles2.Overlay.Pricing;

/// <summary>
/// Result of a price lookup. <see cref="Exalted"/> is the item's value in Exalted Orbs (PoE2's base
/// economy unit). <see cref="Quantity"/> is the listing count / trade volume — a confidence signal:
/// low-volume rows are often mislisted (a 2-listing leveling unique priced at 5000 div).
/// </summary>
public readonly record struct PriceResult(string Name, double Exalted, int Quantity, string Category, int Supply = -1)
{
    public bool LowConfidence(int minQty) => minQty > 0 &&
        (Supply >= 0 ? Supply < minQty : Quantity > 0 && Quantity < minQty);
}

/// <summary>What one item costs in one orb on the exchange. <see cref="Rate"/> is orbs per item (0 = never traded),
/// <see cref="Ex"/> is one orb in Exalted, <see cref="Thin"/> marks a market with almost no trades.</summary>
public readonly record struct PairPrice(string Currency, double Rate, double Ex, bool Thin);

/// <summary>
/// Centralized price source, ported in spirit from the user's PoE1 NinjaPriceService and built around
/// the live <b>poe.ninja</b> PoE2 economy API (the gold-standard source, estimated off the official trade
/// API). Fetches the current league's currency-like + unique prices, converts everything to Exalted, and
/// indexes them by normalized name AND by 2D-art basename (the bridge to in-game item reads: a dropped
/// item's RenderItem .dds basename equals poe.ninja's icon basename), caches to disk, and refreshes on a
/// TTL. Reads are lock-free off volatile snapshots; the whole index is swapped atomically.
///
/// <para>Two poe.ninja endpoints, both returning all rows in one (un-paginated) response:</para>
/// <list type="bullet">
///   <item><b>exchange</b> (<c>.../exchange/current/overview?type=…</c>) — fungible/currency-like rows.
///   <c>items[]</c> maps id→name/image, <c>lines[]</c> carries the price; joined by id.</item>
///   <item><b>stash item</b> (<c>.../stash/current/item/overview?type=Unique…</c>) — uniques, with
///   name/icon/price/listingCount all inline on each <c>lines[]</c> row.</item>
/// </list>
///
/// <para>Each overview expresses <c>primaryValue</c> in its own <c>core.primary</c> currency. The
/// exchange rates give units of each listed currency per primary unit. The primary itself has rate 1.</para>
///
/// <para>Resolve the game's league name against poe.ninja's economy league list, and use that
/// endpoint's league ID for overviews.</para>
///
/// <para>This is the recyclable data source: ground-loot valuation, runeforge rewards, expedition choices,
/// ritual/vendor overlays all consume <see cref="TryByArt"/> / <see cref="TryByName"/>.</para>
/// </summary>
public sealed class PriceBook
{
    // poe.ninja "stash item" overview types (icon → art basename + price inline per line). Mostly
    // uniques, plus PrecursorTablets (the atlas/tower tablets — Overseer/Breach/Ritual/… Tablet), which
    // share this endpoint's shape rather than the exchange one.
    private static readonly string[] UniqueTypes =
        { "UniqueWeapons", "UniqueArmours", "UniqueAccessories", "UniqueFlasks", "UniqueJewels",
          "UniqueCharms", "UniqueSanctumRelics", "UniqueTablets", "PrecursorTablets" };

    // poe.ninja "exchange" currency-like types. Superset of the old poe2scout set — includes
    // SoulCores (poe2scout's "ultimatum"), UncutGems (Uncut Skill/Spirit/Support Gem by level) and
    // LineageSupportGems (named, tradeable). NOTE: individual CUT active skill gems (e.g. "Rain of
    // Blades") are not a traded market on poe.ninja or anywhere — only UncutGems carry a value.
    // "Verisium" is the Expedition-2 / rune-crafting currency family (Runes of Aldur): the Alloys
    // (Mystic/Prismatic/Swift/Runic/… Alloy), Verisium, Starlit Ores, and Crests — the runeforge reward
    // pool. Without it those rewards have no price and draw no overlay label.
    private static readonly string[] ExchangeTypes =
        { "Currency", "Forgemarks", "Runes", "Fragments", "Essences", "Expedition", "Verisium", "Breach", "Ritual",
          "Delirium", "UncutGems", "Abyss", "SoulCores", "LineageSupportGems", "Idols" };

    private const string NinjaExchange = "https://poe.ninja/poe2/api/economy/exchange/current/overview";
    private const string NinjaPairs = "https://poe.ninja/poe2/api/economy/exchange/current/details";
    private const string NinjaStashItem = "https://poe.ninja/poe2/api/economy/stash/current/item/overview";
    private const string NinjaLeagues = "https://poe.ninja/poe2/api/economy/leagues";
    private const int CacheVersion = 4;

    private static readonly HttpClient Http = CreateHttp();
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _cachePath;
    private readonly Func<DateTime> _utcNow;
    private readonly Func<string, Task<string>> _getStringAsync;
    private readonly object _gate = new();

    private sealed record PricedItem(string Name, double Exalted, int Quantity, string Category, int Supply = -1, string? DetailsId = null);

    private enum FeedStatus { Ok, Unavailable, Malformed }
    private readonly record struct FeedResult(NinjaCore? Core, FeedStatus Status, int Rows);

    // One immutable published view: indices, rates, league and fetch time always move together.
    private sealed record Snapshot(
        Dictionary<string, PricedItem> ByArt,
        Dictionary<string, PricedItem> ByName,
        double ExPerDivine,
        double ExPerChaos,
        string League,
        string? SourceLeague,
        DateTime FetchedUtc)
    {
        public bool HasData => ByName.Count > 0 || ByArt.Count > 0;
    }

    private static readonly Snapshot Empty = new(
        new Dictionary<string, PricedItem>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, PricedItem>(StringComparer.OrdinalIgnoreCase),
        1, 1, "", null, DateTime.MinValue);

    // Atomically-swapped snapshots (volatile; lock-free reads on the tick/render thread).
    private volatile Snapshot _snapshot = Empty;
    private volatile bool _fetching;
    private volatile string _status = "not started";
    private Task? _refreshTask;
    private long _revision;
    private int _generation;
    private DateTime _retryAfterUtc = DateTime.MinValue;
    private string? _leagueOverride;
    private string? _detectedLeague; // league name read from game memory (Poe2Live.LeagueName)

    public double ExPerDivine => _snapshot.ExPerDivine;
    public double ExPerChaos => _snapshot.ExPerChaos;
    public bool IsLoaded => _snapshot.HasData;
    public int ItemCount
    {
        get { var snap = _snapshot; return snap.ByArt.Count + snap.ByName.Count; }
    }
    public string League => _snapshot.League;
    public string Status => _status;
    public DateTime LastFetchUtc => _snapshot.FetchedUtc;
    public int RefreshIntervalMinutes { get; set; } = 120;
    public int RetryIntervalMinutes { get; set; } = 15;
    public bool Refreshing => _fetching;
    public long Revision => Interlocked.Read(ref _revision);
    public bool IsStale => !IsFresh(_snapshot, _utcNow());
    public Task PendingRefresh
    {
        get { lock (_gate) return _refreshTask ?? Task.CompletedTask; }
    }

    public PriceBook(string cachePath, string? leagueOverride = null, Func<DateTime>? utcNow = null,
        Func<string, Task<string>>? getStringAsync = null)
    {
        _cachePath = cachePath;
        _leagueOverride = NormalizeLeague(leagueOverride);
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _getStringAsync = getStringAsync ?? (url => Http.GetStringAsync(url));
        TryLoadCache();
    }

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"{RuntimeIdentity.Name}-PriceBook");
        return c;
    }

    private static string? NormalizeLeague(string? league) =>
        string.IsNullOrWhiteSpace(league) ? null : league.Trim();

    private bool IsFresh(Snapshot snap, DateTime now)
    {
        if (!snap.HasData || snap.FetchedUtc == DateTime.MinValue) return false;
        var age = now - snap.FetchedUtc;
        return age >= TimeSpan.Zero && age < TimeSpan.FromMinutes(Math.Max(0, RefreshIntervalMinutes));
    }

    private static bool MatchesDetected(Snapshot snap, string detected) =>
        string.Equals(snap.League, detected, StringComparison.OrdinalIgnoreCase) ||
        (snap.SourceLeague != null && string.Equals(snap.SourceLeague, detected, StringComparison.OrdinalIgnoreCase));

    /// <summary>Set/clear a manual league (e.g. from settings); re-fetches only if the effective league changed.</summary>
    public void SetLeagueOverride(string? league)
    {
        var v = NormalizeLeague(league);
        lock (_gate)
        {
            if (string.Equals(v, _leagueOverride, StringComparison.Ordinal)) return;
            _leagueOverride = v;
            if (v != null && _snapshot.HasData && string.Equals(_snapshot.League, v, StringComparison.OrdinalIgnoreCase))
                return; // already holding this league's data; preserve its freshness
            var detected = _detectedLeague;
            if (v == null && detected != null && _snapshot.HasData && MatchesDetected(_snapshot, detected))
                return;
            InvalidateLocked(v != null ? $"waiting for prices for '{v}'" :
                detected != null ? $"waiting for prices for '{detected}'" : "auto-detect league");
        }
    }

    /// <summary>Report the league read from game memory (Poe2Live.LeagueName, e.g. "HC Runes of Aldur").
    /// When no manual override is set, this is what we price against — it disambiguates the softcore vs
    /// hardcore league that poe2scout reports both as current. A matching cache/current league keeps its
    /// two-hour freshness; a different league drops stale data and triggers a fetch.</summary>
    public void SetDetectedLeague(string? league)
    {
        var v = NormalizeLeague(league);
        lock (_gate)
        {
            if (string.Equals(v, _detectedLeague, StringComparison.Ordinal)) return;
            _detectedLeague = v;
            if (_leagueOverride != null || v == null) return;
            if (_snapshot.HasData && MatchesDetected(_snapshot, v)) return;
            InvalidateLocked($"waiting for prices for '{v}'");
        }
    }

    private void InvalidateLocked(string status)
    {
        _snapshot = Empty;
        Interlocked.Increment(ref _revision);
        _generation++;
        _retryAfterUtc = DateTime.MinValue;
        _status = status;
    }

    /// <summary>Call periodically (cheap when not due). Kicks a background fetch when stale and not already running.</summary>
    public void RefreshIfDue()
    {
        StartFetch(force: false);
    }

    public void ForceRefresh()
    {
        StartFetch(force: true);
    }

    private void StartFetch(bool force)
    {
        lock (_gate)
        {
            if (_fetching) return;
            var now = _utcNow();
            var snap = _snapshot;
            var targetOverride = _leagueOverride;
            var detected = _detectedLeague;
            if (targetOverride != null)
            {
                if (snap.HasData && !string.Equals(snap.League, targetOverride, StringComparison.OrdinalIgnoreCase))
                {
                    InvalidateLocked($"waiting for prices for '{targetOverride}'");
                    snap = _snapshot;
                }
            }
            else if (detected != null && snap.HasData && !MatchesDetected(snap, detected))
            {
                InvalidateLocked($"waiting for prices for '{detected}'");
                snap = _snapshot;
            }
            if (!force)
            {
                if (now < _retryAfterUtc) return;
                if (IsFresh(snap, now)) return;
            }

            string? resolved = null, source = null;
            if (targetOverride != null)
            {
                resolved = targetOverride;
                source = targetOverride;
            }
            else if (detected != null)
            {
                source = detected;
                if (snap.HasData && MatchesDetected(snap, detected)) resolved = snap.League;
            }
            else if (snap.HasData)
            {
                resolved = snap.League; // transient missing detection keeps refreshing the loaded league
            }
            _fetching = true;
            _retryAfterUtc = DateTime.MinValue;
            var generation = _generation;
            _refreshTask = Task.Run(() => FetchAsync(generation, targetOverride, detected, resolved, source));
        }
    }

    /// <summary>Look up a unique by its 2D-art basename (e.g. "Earthbound") — the in-game item read key.</summary>
    public PriceResult? TryByArt(string? artBasename, string? baseType = null)
    {
        if (string.IsNullOrWhiteSpace(artBasename)) return null;
        return Lookup(_snapshot.ByArt, artBasename.Trim(), baseType);
    }

    /// <summary>Look up any priced item (unique or currency) by display name.</summary>
    public PriceResult? TryByName(string? name, string? baseType = null)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return Lookup(_snapshot.ByName, Normalize(LocalizedItemNames.ToEnglish(name)), baseType);
    }

    private readonly Dictionary<string, (DateTime DueUtc, IReadOnlyList<PairPrice>? Prices)> _pairs = new(); // under _gate

    /// <summary>Prices of one exchange item in Divine, Chaos and Exalted. Never blocks: null while loading, empty when
    /// unavailable. Only items asked for are fetched, at most every ten minutes.</summary>
    public IReadOnlyList<PairPrice>? PairPrices(string name)
    {
        var snap = _snapshot;
        if (!snap.HasData) return null;
        if (!snap.ByName.TryGetValue(Normalize(LocalizedItemNames.ToEnglish(name)), out var item)) return [];
        if (item.DetailsId is not { } id) return _fetching ? null : [];
        var url = $"{NinjaPairs}?league={Uri.EscapeDataString(snap.League)}&type={item.Category}&id={Uri.EscapeDataString(id)}";
        lock (_gate)
        {
            var now = _utcNow();
            if (_pairs.TryGetValue(url, out var known) && now < known.DueUtc) return known.Prices;
            _pairs[url] = (now.AddMinutes(10), known.Prices);
            _ = Task.Run(() => FetchPairsAsync(url));
            return known.Prices;
        }
    }

    private async Task FetchPairsAsync(string url)
    {
        IReadOnlyList<PairPrice> prices = [];
        try
        {
            var data = JsonSerializer.Deserialize<NinjaPairDetails>(await _getStringAsync(url).ConfigureAwait(false), Json);
            var pairs = data?.Pairs ?? [];
            var volume = pairs.Sum(p => p.VolumePrimaryValue);
            prices = new[] { "divine", "chaos", "exalted" }
                .Where(c => ValidRate(data?.Core, c) != null)
                .Select(c =>
                {
                    var pair = pairs.Find(p => p.Id == c);
                    return new PairPrice(c, pair?.Rate ?? 0, ValidRate(data?.Core, c)!.Value,
                        (pair?.VolumePrimaryValue ?? 0) < volume * 0.01);
                }).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException) { }
        lock (_gate) _pairs[url] = (_utcNow().AddMinutes(prices.Count > 0 ? 10 : 1), prices);
    }

    // Entries for known base variants live in the same immutable index as their ordinary keys.
    // A separator outside item names avoids collisions and keeps cache serialization straightforward.
    private static string VariantKey(string key, string baseType) => key + '\u001f' + LocalizedItemNames.ToEnglish(baseType);

    private static PriceResult? Lookup(Dictionary<string, PricedItem> index, string key, string? baseType)
    {
        if (!string.IsNullOrWhiteSpace(baseType) && index.TryGetValue(VariantKey(key, baseType), out var exact))
            return new PriceResult(exact.Name, exact.Exalted, exact.Quantity, exact.Category, exact.Supply);
        return index.TryGetValue(key, out var item)
            ? new PriceResult(item.Name, item.Exalted, item.Quantity, item.Category, item.Supply) : null;
    }

    /// <summary>Convert an Exalted value to a short display string in the largest sensible unit.</summary>
    public string Format(double ex)
    {
        if (!double.IsFinite(ex) || ex <= 0) return "";
        var exPerDivine = ExPerDivine;
        if (double.IsFinite(exPerDivine) && exPerDivine > 1 && ex >= exPerDivine)
            return FormatNumber(ex / exPerDivine) + "div";
        return FormatNumber(ex) + "ex";
    }

    private static string FormatNumber(double value) => value >= 0.01
        ? value.ToString("0.##", CultureInfo.InvariantCulture)
        : value.ToString("0.####", CultureInfo.InvariantCulture);

    // ── fetch ────────────────────────────────────────────────────────────────

    private async Task FetchAsync(int generation, string? leagueOverride, string? detected, string? resolved, string? source)
    {
        try
        {
            _status = "fetching…";
            var league = leagueOverride ?? resolved;
            if (string.IsNullOrEmpty(league))
                league = await ResolveLeagueAsync(detected).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(league)) { Fail(generation, "no league"); return; }
            var lg = Uri.EscapeDataString(league);

            var byArt = new Dictionary<string, PricedItem>(StringComparer.OrdinalIgnoreCase);
            var byName = new Dictionary<string, PricedItem>(StringComparer.OrdinalIgnoreCase);
            var prior = _snapshot;
            var priorCategories = prior.HasData &&
                string.Equals(prior.League, league, StringComparison.OrdinalIgnoreCase)
                ? PopulatedCategories(prior) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var malformed = new List<string>();
            var missing = new List<string>();

            double? exPerDivine = null;
            double? exPerChaos = null;
            void CheckFeed(string type, FeedResult feed)
            {
                if (feed.Status == FeedStatus.Malformed) malformed.Add(type);
                else if (feed.Rows == 0 && priorCategories.Contains(type)) missing.Add(type);
                if (feed.Status != FeedStatus.Ok) return;
                exPerDivine ??= ValidRate(feed.Core, "divine");
                exPerChaos ??= ValidRate(feed.Core, "chaos");
            }

            foreach (var type in ExchangeTypes)
                CheckFeed(type, await FetchExchangeAsync(lg, type, byArt, byName).ConfigureAwait(false));
            foreach (var type in UniqueTypes)
                CheckFeed(type, await FetchUniquesAsync(lg, type, byArt, byName).ConfigureAwait(false));

            if (byArt.Count == 0 && byName.Count == 0) { Fail(generation, "fetch returned no rows"); return; }

            if (malformed.Count > 0 || missing.Count > 0 || exPerDivine is not double divineRate || exPerChaos is not double chaosRate)
            {
                var reason = malformed.Count > 0 ? $"malformed {string.Join(", ", malformed)}" :
                    missing.Count > 0 ? $"missing/empty {string.Join(", ", missing)}" : "missing conversion rates";
                Fail(generation, $"degraded refresh rejected ({reason}); {(priorCategories.Count > 0 ? "keeping previous prices" : "no prices available")}, retry in {Math.Max(0, RetryIntervalMinutes)}m");
                return;
            }

            var snap = new Snapshot(byArt, byName, divineRate, chaosRate, league, source, _utcNow());
            lock (_gate)
            {
                if (generation != _generation)
                {
                    _fetching = false; // stale fetch for a previous league; never publish it
                    return;
                }
                _snapshot = snap;
                Interlocked.Increment(ref _revision);
                _fetching = false;
                _retryAfterUtc = DateTime.MinValue;
                _status = $"loaded {byName.Count} by name + {byArt.Count} by art for '{league}'";
            }
            SaveCache(snap);
        }
        catch (Exception ex) { Fail(generation, $"fetch failed: {ex.Message}"); }
    }

    private static HashSet<string> PopulatedCategories(Snapshot snap)
    {
        var categories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in snap.ByArt.Values) categories.Add(item.Category);
        foreach (var item in snap.ByName.Values) categories.Add(item.Category);
        return categories;
    }

    private static double? ValidRate(NinjaCore? core, string currency) =>
        core?.ExaltedPer(currency) is double rate && double.IsFinite(rate) && rate > 0 ? rate : null;

    private void Fail(int generation, string status)
    {
        lock (_gate)
        {
            _fetching = false;
            if (generation != _generation) return;
            _retryAfterUtc = _utcNow().AddMinutes(Math.Max(0, RetryIntervalMinutes));
            _status = status;
        }
    }

    /// <summary>Resolve the configured or detected league to an economy ID. If the game has
    /// supplied neither, poe.ninja lists the active challenge league first.</summary>
    private async Task<string> ResolveLeagueAsync(string? detected)
    {
        List<NinjaLeague> leagues;
        try
        {
            var json = await _getStringAsync(NinjaLeagues).ConfigureAwait(false);
            leagues = JsonSerializer.Deserialize<List<NinjaLeague>>(json, Json) ?? new();
        }
        catch
        {
            return detected ?? ""; // list unreachable — trust the in-game string (already poe.ninja-shaped)
        }

        if (detected != null)
        {
            var match = leagues.FirstOrDefault(l => string.Equals(l.Id, detected, StringComparison.OrdinalIgnoreCase) ||
                                                     string.Equals(l.Name, detected, StringComparison.OrdinalIgnoreCase));
            return match?.Id ?? detected;
        }

        return leagues.FirstOrDefault()?.Id ?? "";
    }

    private async Task<FeedResult> FetchExchangeAsync(string leagueEscaped, string type,
        Dictionary<string, PricedItem> byArt, Dictionary<string, PricedItem> byName)
    {
        var url = $"{NinjaExchange}?league={leagueEscaped}&type={type}";
        NinjaOverview? data;
        try
        {
            data = JsonSerializer.Deserialize<NinjaOverview>(await _getStringAsync(url).ConfigureAwait(false), Json);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            return new FeedResult(null, FeedStatus.Unavailable, 0); // Categories can be unavailable in some leagues.
        }
        catch (JsonException) { return new FeedResult(null, FeedStatus.Malformed, 0); }
        if (data?.Lines == null || data.Core?.ExaltedPerPrimary is not double rate ||
            !double.IsFinite(rate) || rate <= 0) return new FeedResult(null, FeedStatus.Malformed, 0);

        // items[] maps id → name/image; join the priced lines[] to it by id.
        var meta = new Dictionary<string, NinjaItem>(StringComparer.Ordinal);
        if (data.Items != null)
            foreach (var it in data.Items)
                if (!string.IsNullOrEmpty(it.Id)) meta[it.Id] = it;

        var rows = 0;
        foreach (var ln in data.Lines)
        {
            if (ln.Id.ValueKind != JsonValueKind.String) continue; // exchange ids are strings
            var id = ln.Id.GetString();
            if (string.IsNullOrEmpty(id) || !meta.TryGetValue(id, out var m)) continue;
            if (string.IsNullOrWhiteSpace(m.Name) || !double.IsFinite(ln.PrimaryValue) || ln.PrimaryValue <= 0) continue;
            var ex = ln.PrimaryValue * rate;
            if (!double.IsFinite(ex) || ex <= 0) continue;
            var volume = ln.VolumePrimaryValue is double v && double.IsFinite(v) ? Math.Max(0, v) : 0;
            var qty = (int)Math.Clamp(volume, 0, int.MaxValue);
            var units = volume > 0
                ? (int)Math.Clamp(Math.Round(volume / ln.PrimaryValue), 1, int.MaxValue) : -1;
            var item = new PricedItem(m.Name.Trim(), ex, qty, type, units, m.DetailsId);
            Upsert(byName, Normalize(m.Name), item);
            var art = ArtBasenameFromIcon(m.Image);
            if (art != null) Upsert(byArt, art, item, preferVolume: true);
            rows++;
        }
        if (data.Lines.Count > 0 && rows == 0) return new FeedResult(null, FeedStatus.Malformed, 0);
        return new FeedResult(data.Core, FeedStatus.Ok, rows);
    }

    private async Task<FeedResult> FetchUniquesAsync(string leagueEscaped, string type,
        Dictionary<string, PricedItem> byArt, Dictionary<string, PricedItem> byName)
    {
        var url = $"{NinjaStashItem}?league={leagueEscaped}&type={type}";
        NinjaOverview? data;
        try
        {
            data = JsonSerializer.Deserialize<NinjaOverview>(await _getStringAsync(url).ConfigureAwait(false), Json);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            return new FeedResult(null, FeedStatus.Unavailable, 0);
        }
        catch (JsonException) { return new FeedResult(null, FeedStatus.Malformed, 0); }
        if (data?.Lines == null || data.Core?.ExaltedPerPrimary is not double rate ||
            !double.IsFinite(rate) || rate <= 0) return new FeedResult(null, FeedStatus.Malformed, 0);

        var rows = 0;
        foreach (var ln in data.Lines)
        {
            if (string.IsNullOrWhiteSpace(ln.Name) || !double.IsFinite(ln.PrimaryValue) || ln.PrimaryValue <= 0) continue;
            var ex = ln.PrimaryValue * rate;
            if (!double.IsFinite(ex) || ex <= 0) continue;
            var item = new PricedItem(ln.Name.Trim(), ex, ln.ListingCount ?? 0, type, ln.ListingCount ?? -1);
            var key = Normalize(ln.Name);
            Upsert(byName, key, item, preferVolume: true);
            if (!string.IsNullOrWhiteSpace(ln.BaseType)) Upsert(byName, VariantKey(key, ln.BaseType), item, preferVolume: true);
            var art = ArtBasenameFromIcon(ln.Icon);
            if (art != null)
            {
                Upsert(byArt, art, item, preferVolume: true);
                if (!string.IsNullOrWhiteSpace(ln.BaseType)) Upsert(byArt, VariantKey(art, ln.BaseType), item, preferVolume: true);
            }
            rows++;
        }
        if (data.Lines.Count > 0 && rows == 0) return new FeedResult(null, FeedStatus.Malformed, 0);
        return new FeedResult(data.Core, FeedStatus.Ok, rows);
    }

    /// <summary>Insert/replace on a key collision. For uniques the common listing wins. By ART,
    /// currency TIERS share one icon (Exalted/Greater/Perfect Exalted → same "CurrencyAddModToRare" art),
    /// so keeping the most VALUABLE made every plain Exalted inherit Perfect Exalted's price — instead keep
    /// the MOST-TRADED listing (<paramref name="preferVolume"/>), which is the common drop.</summary>
    private static void Upsert(Dictionary<string, PricedItem> map, string key, PricedItem item, bool preferVolume = false)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (!map.TryGetValue(key, out var cur)) { map[key] = item; return; }
        var replace = preferVolume
            ? item.Quantity > cur.Quantity || (item.Quantity == cur.Quantity && item.Exalted > cur.Exalted)
            : item.Exalted > cur.Exalted;
        if (replace) map[key] = item;
    }

    /// <summary>poe.ninja icon → basename. ".../<hash>/Earthbound.png" → "Earthbound" (handles both the
    /// absolute web.poecdn.com unique icons and the relative "/gen/image/.../X.png" currency images).</summary>
    private static string? ArtBasenameFromIcon(string? iconUrl)
    {
        if (string.IsNullOrWhiteSpace(iconUrl)) return null;
        var noQuery = iconUrl.Split('?')[0];
        var seg = noQuery.Split('/').LastOrDefault();
        if (string.IsNullOrWhiteSpace(seg)) return null;
        var dot = seg.LastIndexOf('.');
        var name = dot > 0 ? seg[..dot] : seg;
        return name.Length >= 2 ? name : null;
    }

    private static string Normalize(string s) => s.Trim();

    // ── disk cache ─────────────────────────────────────────────────────────────

    private sealed class CacheDto
    {
        public int Version { get; set; }
        public string League { get; set; } = "";
        public string? SourceLeague { get; set; }
        public DateTime FetchedUtc { get; set; }
        public double ExPerDivine { get; set; }
        public double ExPerChaos { get; set; }
        public Dictionary<string, PricedItem> ByArt { get; set; } = new();
        public Dictionary<string, PricedItem> ByName { get; set; } = new();
    }

    private static DateTime AsUtc(DateTime t) => t == default ? DateTime.MinValue :
        t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : DateTime.SpecifyKind(t, DateTimeKind.Utc);

    private void TryLoadCache()
    {
        try
        {
            if (!File.Exists(_cachePath)) { _status = "no cache; will fetch"; return; }
            var dto = JsonSerializer.Deserialize<CacheDto>(File.ReadAllText(_cachePath), Json);
            if (dto is null || dto.Version is < 1 or > CacheVersion)
            {
                _status = "outdated price cache; will fetch";
                return;
            }
            // Honor a configured league: a cache for a different league shouldn't be used.
            if (_leagueOverride != null && !string.Equals(dto.League, _leagueOverride, StringComparison.OrdinalIgnoreCase))
            {
                _status = $"cache is for '{dto.League}'; will fetch '{_leagueOverride}'";
                return;
            }
            var byArt = new Dictionary<string, PricedItem>(dto.ByArt, StringComparer.OrdinalIgnoreCase);
            var byName = new Dictionary<string, PricedItem>(dto.ByName, StringComparer.OrdinalIgnoreCase);
            if (byArt.Count == 0 && byName.Count == 0) { _status = "empty price cache; will fetch"; return; }
            var league = dto.League ?? "";
            _snapshot = new Snapshot(byArt, byName,
                double.IsFinite(dto.ExPerDivine) && dto.ExPerDivine > 0 ? dto.ExPerDivine : 1,
                double.IsFinite(dto.ExPerChaos) && dto.ExPerChaos > 0 ? dto.ExPerChaos : 1,
                league,
                string.IsNullOrWhiteSpace(dto.SourceLeague) ? null : dto.SourceLeague.Trim(),
                dto.Version == CacheVersion ? AsUtc(dto.FetchedUtc) : DateTime.MinValue);
            Interlocked.Increment(ref _revision);
            _status = $"cache: {byArt.Count + byName.Count} entries for '{league}'";
        }
        catch (Exception ex) { _status = $"cache load failed: {ex.Message}"; }
    }

    private void SaveCache(Snapshot snap)
    {
        var tmp = _cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var dir = Path.GetDirectoryName(_cachePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var dto = new CacheDto
            {
                Version = CacheVersion, League = snap.League, SourceLeague = snap.SourceLeague,
                FetchedUtc = snap.FetchedUtc, ExPerDivine = snap.ExPerDivine, ExPerChaos = snap.ExPerChaos,
                ByArt = new(snap.ByArt), ByName = new(snap.ByName),
            };
            File.WriteAllText(tmp, JsonSerializer.Serialize(dto, Json));
            File.Move(tmp, _cachePath, true);
        }
        catch
        {
            try { File.Delete(tmp); } catch { }
        }
    }

    // ── DTOs ─────────────────────────────────────────────────────────────────────

    private sealed class NinjaLeague
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
    }

    // poe.ninja overview (both exchange + stash item share this shape).
    private sealed class NinjaOverview
    {
        public NinjaCore? Core { get; set; }
        public List<NinjaLine>? Lines { get; set; }
        public List<NinjaItem>? Items { get; set; }   // exchange only (id→name/image); empty for uniques
    }
    private sealed class NinjaPairDetails
    {
        public NinjaCore? Core { get; set; }
        public List<NinjaPair>? Pairs { get; set; }
    }
    private sealed class NinjaPair
    {
        public string Id { get; set; } = "";
        public double Rate { get; set; }               // Units of this currency per item.
        public double VolumePrimaryValue { get; set; }
    }
    private sealed class NinjaCore
    {
        public Dictionary<string, double>? Rates { get; set; }   // Units per primary currency.
        public string? Primary { get; set; }
        public double? ExaltedPerPrimary => UnitsPerPrimary("exalted");

        public double? ExaltedPer(string currency) => ExaltedPerPrimary / UnitsPerPrimary(currency);

        private double? UnitsPerPrimary(string currency)
        {
            if (string.IsNullOrWhiteSpace(Primary)) return null;
            if (string.Equals(Primary, currency, StringComparison.OrdinalIgnoreCase)) return 1;
            return Rates != null && Rates.TryGetValue(currency, out var rate) && double.IsFinite(rate) && rate > 0
                ? rate : null;
        }
    }
    private sealed class NinjaItem
    {
        public string Id { get; set; } = "";       // string id ("exalted", "divine", …) on exchange
        public string Name { get; set; } = "";
        public string? Image { get; set; }
        public string? DetailsId { get; set; }     // key of the pair price endpoint
    }
    private sealed class NinjaLine
    {
        // id is a string on the exchange endpoint and a number on the uniques endpoint — read raw and
        // branch on ValueKind (uniques carry name/icon inline so their id is unused).
        public JsonElement Id { get; set; }
        public string? Name { get; set; }            // uniques: display name
        public string? BaseType { get; set; }        // uniques: base item variant
        public string? Icon { get; set; }            // uniques: absolute art url
        public double PrimaryValue { get; set; }     // Value in the overview's primary currency.
        public double? VolumePrimaryValue { get; set; } // exchange: trade volume (confidence)
        public int? ListingCount { get; set; }       // uniques: listing count (confidence)
    }
}
