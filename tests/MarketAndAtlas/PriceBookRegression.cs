#nullable enable
using System.Globalization;
using System.Net;
using System.Text.Json;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Items;
using NotEnoughExiles2.Overlay.Pricing;

/// <summary>Offline pricing/cache regression fixtures. No network or game access.</summary>
internal static class PriceBookRegression
{
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private static DateTime Utc(int day, int hour, int minute = 0) =>
        new(2026, 12, day, hour, minute, 0, DateTimeKind.Utc);

    private static string TempCache()
    {
        var path = Path.Combine(Path.GetTempPath(), $"notenoughexiles2-price-{Guid.NewGuid():N}.json");
        return path;
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
        try { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); } catch { }
    }

    private static void WriteCache(string path, string league, string? source, DateTime fetchedUtc,
        double exOrb = 20, double uniqueEx = 300, double exPerDivine = 150, double exPerChaos = 50, int version = 4)
    {
        var dto = new
        {
            Version = version,
            League = league,
            SourceLeague = source,
            FetchedUtc = fetchedUtc,
            ExPerDivine = exPerDivine,
            ExPerChaos = exPerChaos,
            ByName = new Dictionary<string, object>
            {
                ["Exalted Orb"] = new { Name = "Exalted Orb", Exalted = exOrb, Quantity = 100, Category = "Currency", Supply = 500 },
                ["Test Unique"] = new { Name = "Test Unique", Exalted = uniqueEx, Quantity = 50, Category = "UniqueWeapons", Supply = 50 },
            },
            ByArt = new Dictionary<string, object>
            {
                ["TestUnique"] = new { Name = "Test Unique", Exalted = uniqueEx, Quantity = 50, Category = "UniqueWeapons", Supply = 50 },
            },
        };
        File.WriteAllText(path, JsonSerializer.Serialize(dto));
    }

    private static string FeedResponse(string url, double exOrb, double uniqueEx,
        bool includeDivine = true, bool includeChaos = true)
    {
        if (url.Contains("/economy/leagues", StringComparison.Ordinal))
            return """[{"id":"test-sc","name":"Test SC"},{"id":"test-hc","name":"Test HC"}]""";

        var rates = new Dictionary<string, double> { ["exalted"] = 1 };
        if (includeDivine) rates["divine"] = 1.0 / 128.0;
        if (includeChaos) rates["chaos"] = 1.0 / 32.0;
        if (url.Contains("/exchange/", StringComparison.Ordinal) && url.Contains("type=Currency", StringComparison.Ordinal))
        {
            return JsonSerializer.Serialize(new
            {
                core = new { primary = "exalted", rates },
                items = new[] { new { id = "exalted", name = "Exalted Orb", image = "/gen/image/x/CurrencyAddModToRare.png" } },
                lines = new[] { new { id = "exalted", primaryValue = exOrb, volumePrimaryValue = exOrb * 100 } },
            });
        }
        if (url.Contains("/stash/", StringComparison.Ordinal) && url.Contains("type=UniqueWeapons", StringComparison.Ordinal))
        {
            return JsonSerializer.Serialize(new
            {
                core = new { primary = "exalted", rates },
                lines = new[]
                {
                    new { id = 0, name = "Test Unique", baseType = "Test Base",
                        icon = "https://web.poecdn.com/gen/image/x/TestUnique.png",
                        primaryValue = uniqueEx, listingCount = 50 },
                },
            });
        }
        return JsonSerializer.Serialize(new
        {
            core = new { primary = "exalted", rates },
            items = Array.Empty<object>(),
            lines = Array.Empty<object>(),
        });
    }

    private static string EmptyResponse()
    {
        var rates = new Dictionary<string, double> { ["exalted"] = 1, ["divine"] = 1.0 / 128.0, ["chaos"] = 1.0 / 32.0 };
        return JsonSerializer.Serialize(new
        {
            core = new { primary = "exalted", rates },
            items = Array.Empty<object>(),
            lines = Array.Empty<object>(),
        });
    }

    private sealed class FakeServer
    {
        public readonly List<string> Requests = new();
        public double ExaltedOrbEx = 20;
        public double UniqueEx = 300;
        public int Mode; // 0 = success, 1 = network error, 2 = empty feeds
        public TaskCompletionSource<string>? FirstGate;
        public Func<string, string?>? Override;
        public Func<string, Exception?>? Throw;

        public int Count { get { lock (Requests) return Requests.Count; } }

        public string[] Snapshot() { lock (Requests) return Requests.ToArray(); }

        public Task<string> Get(string url)
        {
            bool first;
            lock (Requests)
            {
                Requests.Add(url);
                first = Requests.Count == 1;
            }
            if (first && FirstGate != null) return FirstGate.Task;
            if (Mode == 1) throw new HttpRequestException("offline");
            if (Mode == 2) return Task.FromResult(EmptyResponse());
            if (Throw?.Invoke(url) is { } thrown) throw thrown;
            if (Override?.Invoke(url) is { } payload) return Task.FromResult(payload);
            return Task.FromResult(FeedResponse(url, ExaltedOrbEx, UniqueEx));
        }
    }

    public static void Run()
    {
        FormattingAndLookup();
        CacheExpiryRestartAndSingleFlight();
        FailureBackoffAndNoInventedPrices();
        DegradedRefreshProtection();
        LeagueSeparationAndInFlightDiscard();
        StashStackFormatting();
        ExchangePairPrices();
    }

    private static void ExchangePairPrices()
    {
        var path = TempCache();
        try
        {
            var now = Utc(26, 12);
            var server = new FakeServer
            {
                Override = url => url.Contains("/details?", StringComparison.Ordinal)
                    ? """{"core":{"primary":"divine","rates":{"exalted":342,"chaos":24.53}},"pairs":[{"id":"divine","rate":0.5395,"volumePrimaryValue":576},{"id":"exalted","rate":151,"volumePrimaryValue":2},{"id":"chaos","rate":14.94,"volumePrimaryValue":2054}]}"""
                    : url.Contains("type=Fragments", StringComparison.Ordinal)
                        ? """{"core":{"primary":"exalted","rates":{"divine":0.0078125,"chaos":0.03125}},"items":[{"id":"king","name":"Test Fragment","detailsId":"test:king"}],"lines":[{"id":"king","primaryValue":200}]}"""
                        : null,
            };
            var book = new PriceBook(path, "test-sc", () => now, server.Get);
            Check(book.PairPrices("Test Fragment") is null, "Pair prices wait for the price list");
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.PairPrices("Unknown") is { Count: 0 }, "Unknown items have no pair prices");
            var before = server.Count;
            IReadOnlyList<PairPrice> Wait()
            {
                IReadOnlyList<PairPrice>? prices = null;
                Check(SpinWait.SpinUntil(() => (prices = book.PairPrices("Test Fragment")) != null, 5000), "Pair prices should load");
                return prices!;
            }
            var pairs = Wait();
            Check(pairs.Count == 3 && pairs[0] == new PairPrice("divine", 0.5395, 342, false) &&
                  pairs[1].Rate == 14.94 && Math.Abs(pairs[1].Ex - 342 / 24.53) < 1e-9 && pairs[2] is { Ex: 1, Thin: true },
                "Pair prices keep each orb's own rate and flag rarely traded pairs");
            Check(server.Count == before + 1 && server.Snapshot()[^1].EndsWith("league=test-sc&type=Fragments&id=test%3Aking", StringComparison.Ordinal),
                "Repeated ticks request one pair page once");

            var failing = new PriceBook(path, "test-sc", () => now, _ => throw new HttpRequestException("offline"));
            Check(SpinWait.SpinUntil(() => failing.PairPrices("Test Fragment") is { Count: 0 }, 5000), "Failed pair requests report no prices");
        }
        finally { Cleanup(path); }
    }

    private static void FormattingAndLookup()
    {
        var path = TempCache();
        try
        {
            var now = Utc(20, 12);
            WriteCache(path, "test-sc", "Test SC", now);
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                var book = new PriceBook(path, null, () => now);
                Check(book.IsLoaded && !book.IsStale, "Fresh cache should load as fresh");
                Check(book.RefreshIntervalMinutes == 120, "Default refresh interval should be two hours");
                Check(book.Format(20) == "20ex", "Whole Exalted amount should format compactly and culture-independently");
                Check(book.Format(1.5) == "1.5ex", "Fractional Exalted amount should use invariant decimal separator");
                Check(book.Format(0.001) == "0.001ex", "Small positive Exalted amount should stay visible");
                Check(book.Format(150) == "1div" && book.Format(225) == "1.5div" && book.Format(200) == "1.33div",
                    "Divine conversion should be preserved at and above the Divine rate");
                Check(book.Format(0) == "" && book.Format(-1) == "" && book.Format(double.NaN) == "" &&
                      book.Format(double.PositiveInfinity) == "", "Invalid/unpriced values should not render as zero prices");
                Check(book.TryByName("Exalted Orb")?.Exalted == 20 && book.TryByArt("TestUnique")?.Name == "Test Unique",
                    "Name and art lookups resolve cached entries");
                Check(book.TryByName("Missing Item") is null && book.TryByArt("MissingArt") is null,
                    "Unknown items remain unpriced");
                Check(book.TryByArt("Exalted Orb") is null && book.TryByName("TestUnique") is null,
                    "Name and art indexes must not cross-match");
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }
        finally { Cleanup(path); }
    }

    private static void CacheExpiryRestartAndSingleFlight()
    {
        var path = TempCache();
        try
        {
            var now = Utc(20, 12);
            var initial = now.AddMinutes(-119);
            WriteCache(path, "test-sc", "Test SC", initial);
            var server = new FakeServer();
            var book = new PriceBook(path, null, () => now, server.Get);
            Check(book.IsLoaded && !book.IsStale && book.LastFetchUtc == initial, "119-minute cache should load immediately");
            book.SetDetectedLeague("Test SC");
            Check(book.LastFetchUtc == initial && book.TryByName("Exalted Orb")?.Exalted == 20,
                "Detected league matching the cache must preserve freshness");
            for (var i = 0; i < 100; i++) book.RefreshIfDue();
            Check(server.Count == 0, "Repeated ticks on a fresh cache must not request poe.ninja");

            now = now.AddMinutes(2); // cache age 121 minutes
            Check(book.IsStale, "Expired cache should be marked stale");
            server.ExaltedOrbEx = 25;
            var gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            server.FirstGate = gate;

            Parallel.For(0, 50, _ => book.RefreshIfDue());
            Check(SpinWait.SpinUntil(() => server.Count > 0, 5000), "Stale cache should start a background refresh");
            Check(book.Refreshing, "Refresh state should be observable");
            for (var i = 0; i < 20; i++) book.RefreshIfDue();
            Check(server.Count == 1, "Repeated/concurrent ticks must single-flight one refresh");
            Check(book.IsLoaded && book.TryByName("Exalted Orb")?.Exalted == 20,
                "Valid stale data stays visible while refreshing in the background");

            gate.SetResult(FeedResponse(server.Snapshot()[0], server.ExaltedOrbEx, server.UniqueEx));
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.Refreshing == false && book.TryByName("Exalted Orb")?.Exalted == 25,
                "Successful refresh should swap in new prices");
            Check(book.LastFetchUtc == now && !book.IsStale, "Successful refresh should reset freshness");
            Check(server.Count == 24, "Exactly one fetch pass (24 feed requests) should run");

            // Restart at the same clock: the saved cache (with its detected-league alias) is fresh and reused.
            var requestsBefore = server.Count;
            var restarted = new PriceBook(path, null, () => now, server.Get);
            restarted.SetDetectedLeague("Test SC");
            for (var i = 0; i < 20; i++) restarted.RefreshIfDue();
            Check(restarted.IsLoaded && restarted.LastFetchUtc == now && restarted.TryByName("Exalted Orb")?.Exalted == 25,
                "Saved two-hour cache should be reused across restart");
            Check(server.Count == requestsBefore, "Fresh cache across restart must not trigger a refresh");
            Check(restarted.Format(20) == "20ex", "Restarted cache keeps compact price formatting");
        }
        finally { Cleanup(path); }
    }

    private static void FailureBackoffAndNoInventedPrices()
    {
        var path = TempCache();
        var emptyPath = TempCache();
        try
        {
            var now = Utc(20, 12);
            var fetched = now.AddMinutes(-121);
            WriteCache(path, "test-sc", "Test SC", fetched);
            var server = new FakeServer { Mode = 1 };
            var book = new PriceBook(path, null, () => now, server.Get);
            book.SetDetectedLeague("Test SC");
            Check(book.IsStale, "Old cache should be stale");
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.Status.Contains("failed", StringComparison.OrdinalIgnoreCase), "Failure status should be visible");
            Check(book.IsLoaded && book.TryByName("Exalted Orb")?.Exalted == 20, "Failed refresh keeps prior valid prices");
            Check(book.LastFetchUtc == fetched && book.IsStale, "Failed refresh must not look fresh");
            Check(server.Count == 1, "Systemic network failure should stop the pass instead of spamming every feed");

            now = now.AddMinutes(5);
            for (var i = 0; i < 50; i++) book.RefreshIfDue();
            Check(server.Count == 1, "Failed refresh retries are throttled");

            now = now.AddMinutes(15); // 20 minutes since failure (> 15 minute retry)
            server.Mode = 0;
            server.ExaltedOrbEx = 30;
            var before = server.Count;
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.TryByName("Exalted Orb")?.Exalted == 30 && book.LastFetchUtc == now && !book.IsStale,
                "Successful retry publishes fresh data and clears stale state");
            Check(server.Count - before == 24, "Successful retry runs one 24-feed pass");

            now = now.AddMinutes(121);
            server.Mode = 2; // every feed returns empty rows
            before = server.Count;
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.Status.Contains("no rows", StringComparison.OrdinalIgnoreCase), "Empty feed result reports no rows");
            Check(book.IsLoaded && book.TryByName("Exalted Orb")?.Exalted == 30 && book.IsStale && book.LastFetchUtc < now,
                "Empty feed result retains prior data as stale, never fresh");
            Check(server.Count - before == 24, "Empty feeds complete one pass before backing off");
            now = now.AddMinutes(5);
            for (var i = 0; i < 50; i++) book.RefreshIfDue();
            Check(server.Count - before == 24, "Empty-feed failure retries are throttled");

            now = now.AddMinutes(15);
            server.Mode = 0;
            server.ExaltedOrbEx = 35;
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.TryByName("Exalted Orb")?.Exalted == 35 && !book.IsStale, "Recovery after backoff restores freshness");

            // No cache + network failure must not fabricate a price.
            now = Utc(20, 14);
            var emptyServer = new FakeServer { Mode = 1 };
            var emptyBook = new PriceBook(emptyPath, null, () => now, emptyServer.Get);
            emptyBook.SetDetectedLeague("Test HC");
            emptyBook.RefreshIfDue();
            emptyBook.PendingRefresh.GetAwaiter().GetResult();
            Check(!emptyBook.IsLoaded && emptyBook.IsStale && emptyBook.TryByName("Exalted Orb") is null &&
                  emptyBook.Format(0) == "", "Failed cold fetch leaves pricing unavailable, not invented");
            Check(emptyBook.Status.Contains("failed", StringComparison.OrdinalIgnoreCase), "Cold fetch failure is reported");
            Check(emptyServer.Count <= 2, "Cold fetch failure aborts after league lookup + first feed");
        }
        finally { Cleanup(path); Cleanup(emptyPath); }
    }

    private static void DegradedRefreshProtection()
    {
        var variants = new (string Label, Func<string, string?>? Override, Func<string, Exception?>? Throw)[]
        {
            ("malformed", url => url.Contains("type=UniqueWeapons", StringComparison.Ordinal) ? "{\"core\":" : null, null),
            ("empty", url => url.Contains("type=UniqueWeapons", StringComparison.Ordinal) ? EmptyResponse() : null, null),
            ("unavailable", null, url => url.Contains("type=UniqueWeapons", StringComparison.Ordinal)
                ? new HttpRequestException("missing", null, HttpStatusCode.NotFound) : null),
        };
        foreach (var (label, over, thrown) in variants)
        {
            var path = TempCache();
            try
            {
                var now = Utc(20, 12);
                var fetched = now.AddMinutes(-121);
                WriteCache(path, "test-sc", "Test SC", fetched);
                var cachedBefore = File.ReadAllText(path);
                var server = new FakeServer { ExaltedOrbEx = 25, UniqueEx = 400, Override = over, Throw = thrown };
                var book = new PriceBook(path, null, () => now, server.Get);
                Check(book.TryByName("Exalted Orb")?.Exalted == 20 && book.TryByName("Test Unique")?.Exalted == 300 &&
                      book.IsStale && book.Revision == 1, $"{label}: stale same-league cache starts intact");
                book.RefreshIfDue();
                book.PendingRefresh.GetAwaiter().GetResult();
                Check(book.Status.Contains("degraded", StringComparison.OrdinalIgnoreCase) &&
                      book.Status.Contains("retry", StringComparison.OrdinalIgnoreCase),
                    $"{label}: degraded refresh reports rejection and retry");
                Check(book.TryByName("Exalted Orb")?.Exalted == 20 && book.TryByName("Test Unique")?.Exalted == 300 &&
                      book.TryByArt("TestUnique")?.Exalted == 300,
                    $"{label}: degraded refresh keeps prior known-good prices");
                Check(book.LastFetchUtc == fetched && book.IsStale && book.Revision == 1 && !book.Refreshing,
                    $"{label}: old data never becomes fresh or bumps revision");
                Check(book.ExPerDivine == 150 && book.ExPerChaos == 50,
                    $"{label}: known-good conversion rates survive");
                Check(server.Count == 24, $"{label}: one ordinary 24-feed pass, no request amplification");
                Check(File.ReadAllText(path) == cachedBefore, $"{label}: degraded refresh does not overwrite disk cache");

                now = now.AddMinutes(5);
                for (var i = 0; i < 20; i++) book.RefreshIfDue();
                Check(server.Count == 24, $"{label}: degraded retry backs off for 15 minutes");

                now = now.AddMinutes(15);
                server.Override = null;
                server.Throw = null;
                server.ExaltedOrbEx = 30;
                server.UniqueEx = 450;
                book.RefreshIfDue();
                book.PendingRefresh.GetAwaiter().GetResult();
                Check(book.TryByName("Exalted Orb")?.Exalted == 30 && book.TryByName("Test Unique")?.Exalted == 450 &&
                      book.TryByArt("TestUnique")?.Exalted == 450 && !book.IsStale && book.LastFetchUtc == now &&
                      book.Revision == 2 && server.Count == 48,
                    $"{label}: full recovery publishes fresh data in one pass");

                var restarted = new PriceBook(path, null, () => now, server.Get);
                for (var i = 0; i < 20; i++) restarted.RefreshIfDue();
                Check(restarted.TryByName("Exalted Orb")?.Exalted == 30 &&
                      restarted.TryByArt("TestUnique")?.Exalted == 450 &&
                      restarted.LastFetchUtc == now && !restarted.IsStale && server.Count == 48,
                    $"{label}: recovered two-hour cache is reused across restart");
            }
            finally { Cleanup(path); }
        }

        // Missing conversion rates reject the pass instead of falling back to an invented 1:1 rate.
        foreach (var (label, includeDivine, includeChaos) in new[] { ("no divine", false, true), ("no chaos", true, false) })
        {
            var path = TempCache();
            try
            {
                var now = Utc(20, 12);
                var fetched = now.AddMinutes(-121);
                WriteCache(path, "test-sc", "Test SC", fetched);
                var server = new FakeServer
                {
                    Override = url => url.Contains("/economy/leagues", StringComparison.Ordinal)
                        ? null : FeedResponse(url, 25, 400, includeDivine, includeChaos),
                };
                var book = new PriceBook(path, null, () => now, server.Get);
                book.RefreshIfDue();
                book.PendingRefresh.GetAwaiter().GetResult();
                Check(book.Status.Contains("degraded", StringComparison.OrdinalIgnoreCase) &&
                      book.Status.Contains("rate", StringComparison.OrdinalIgnoreCase),
                    $"{label}: missing conversion rates are rejected explicitly");
                Check(book.TryByName("Exalted Orb")?.Exalted == 20 && book.ExPerDivine == 150 &&
                      book.ExPerChaos == 50 && book.IsStale && book.LastFetchUtc == fetched,
                    $"{label}: prior prices/rates survive without an invented fallback");
            }
            finally { Cleanup(path); }
        }

        // A degraded first fetch for a new league publishes nothing; old league data is gone and stays gone.
        var newPath = TempCache();
        try
        {
            var now = Utc(20, 12);
            WriteCache(newPath, "test-sc", "Test SC", now.AddMinutes(-121));
            var server = new FakeServer { ExaltedOrbEx = 25, UniqueEx = 400 };
            var book = new PriceBook(newPath, null, () => now, server.Get);
            book.SetDetectedLeague("Test HC");
            Check(!book.IsLoaded && book.TryByName("Exalted Orb") is null,
                "New league drops the old league cache before fetching");
            var revision = book.Revision;
            server.Override = url => url.Contains("type=UniqueWeapons", StringComparison.Ordinal) ? "not json" : null;
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(!book.IsLoaded && book.League == "" && book.TryByName("Exalted Orb") is null && book.IsStale &&
                  book.Revision == revision, "Degraded new-league fetch publishes nothing and preserves revision");
            Check(book.Status.Contains("degraded", StringComparison.OrdinalIgnoreCase),
                "Degraded new-league fetch reports rejection");
            Check(book.Status.Contains("no prices available"), "New league failure cannot claim retained prices");
            Check(server.Count == 25, "New league degraded fetch is one league lookup plus one feed pass");
            now = now.AddMinutes(5);
            for (var i = 0; i < 20; i++) book.RefreshIfDue();
            Check(server.Count == 25, "Degraded new-league retry is throttled");
            now = now.AddMinutes(15);
            server.Override = null;
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.League == "test-hc" && book.IsLoaded && !book.IsStale &&
                  book.TryByName("Exalted Orb")?.Exalted == 25 && book.TryByName("Test Unique")?.Exalted == 400 &&
                  server.Count == 50, "New league recovers after backoff with fresh prices");
        }
        finally { Cleanup(newPath); }

        // An unavailable category with no prior rows is legitimately absent from the league, not degradation.
        var absentPath = TempCache();
        try
        {
            var now = Utc(20, 12);
            WriteCache(absentPath, "test-sc", "Test SC", now.AddMinutes(-121));
            var server = new FakeServer
            {
                ExaltedOrbEx = 40, UniqueEx = 500,
                Throw = url => url.Contains("type=Verisium", StringComparison.Ordinal)
                    ? new HttpRequestException("absent", null, HttpStatusCode.NotFound) : null,
            };
            var book = new PriceBook(absentPath, null, () => now, server.Get);
            book.RefreshIfDue();
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(!book.IsStale && book.TryByName("Exalted Orb")?.Exalted == 40 &&
                  book.TryByName("Test Unique")?.Exalted == 500 && server.Count == 24,
                "Unavailable category with no prior rows does not block a valid refresh");
        }
        finally { Cleanup(absentPath); }
    }

    private static void LeagueSeparationAndInFlightDiscard()
    {
        var path = TempCache();
        var inflightPath = TempCache();
        try
        {
            var now = Utc(20, 12);
            WriteCache(path, "test-sc", "Test SC", now);
            var server = new FakeServer { ExaltedOrbEx = 30 };
            var book = new PriceBook(path, null, () => now, server.Get);
            book.SetDetectedLeague("Test SC");
            Check(book.League == "test-sc" && book.TryByName("Exalted Orb")?.Exalted == 20, "SC cache starts active");

            book.SetDetectedLeague("Test HC");
            Check(!book.IsLoaded && book.League == "" && book.IsStale && book.TryByName("Exalted Orb") is null,
                "A different detected league immediately drops stale SC prices");
            server.FirstGate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            book.RefreshIfDue();
            Check(SpinWait.SpinUntil(() => server.Count > 0, 5000), "HC refresh should start");
            Check(!book.IsLoaded, "Old league prices must not appear while the new league loads");
            server.FirstGate.SetResult(FeedResponse(server.Snapshot()[0], server.ExaltedOrbEx, server.UniqueEx));
            book.PendingRefresh.GetAwaiter().GetResult();
            Check(book.League == "test-hc" && book.TryByName("Exalted Orb")?.Exalted == 30 && !book.IsStale,
                "HC prices load after resolving the detected league");
            Check(server.Snapshot().Any(u => u.Contains("league=test-hc", StringComparison.Ordinal)),
                "Feed requests use the HC league ID");

            var restartRequests = new List<string>();
            var restarted = new PriceBook(path, null, () => now, url =>
            {
                lock (restartRequests) restartRequests.Add(url);
                return Task.FromResult(FeedResponse(url, 30, 300));
            });
            restarted.SetDetectedLeague("Test HC");
            Check(restarted.IsLoaded, "Saved HC cache loads when the detected league matches");
            ScreenLeagues(restarted, restartRequests, 0);
            restarted.SetDetectedLeague("Test SC");
            Check(!restarted.IsLoaded && restarted.TryByName("Exalted Orb") is null,
                "A mismatched detected league must not reuse another league's cache");

            var wrongOverride = new PriceBook(path, "Different League", () => now, url =>
            {
                lock (restartRequests) restartRequests.Add(url);
                return Task.FromResult(FeedResponse(url, 40, 300));
            });
            Check(!wrongOverride.IsLoaded && wrongOverride.TryByName("Exalted Orb") is null,
                "Override must reject a cache belonging to another league");
            wrongOverride.RefreshIfDue();
            wrongOverride.PendingRefresh.GetAwaiter().GetResult();
            Check(wrongOverride.League == "Different League" && wrongOverride.TryByName("Exalted Orb")?.Exalted == 40,
                "Override fetch uses the requested league");
            wrongOverride.SetLeagueOverride("Another League");
            Check(!wrongOverride.IsLoaded && wrongOverride.TryByName("Exalted Orb") is null,
                "Changing override clears old league prices instead of treating them as current");
            wrongOverride.SetLeagueOverride("Different League");
            Check(!wrongOverride.IsLoaded, "Switching back after a clear requires a fresh fetch");

            // In-flight old-league response must never publish after the detected league changes.
            var start = Utc(20, 12);
            WriteCache(inflightPath, "test-sc", "Test SC", start.AddMinutes(-121));
            var gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var delays = new List<string>();
            Func<string, Task<string>> fetch = url =>
            {
                bool first;
                lock (delays)
                {
                    delays.Add(url);
                    first = delays.Count == 1;
                }
                if (first) return gate.Task;
                return Task.FromResult(FeedResponse(url, 55, 300));
            };
            var inflight = new PriceBook(inflightPath, null, () => start, fetch);
            inflight.SetDetectedLeague("Test SC");
            inflight.RefreshIfDue();
            Check(SpinWait.SpinUntil(() => { lock (delays) return delays.Count > 0; }, 5000),
                "Stale SC refresh should start");
            var oldTask = inflight.PendingRefresh;
            inflight.SetDetectedLeague("Test HC");
            Check(!inflight.IsLoaded, "Changing league during an in-flight fetch clears stale SC data");
            gate.SetResult(FeedResponse(delays[0], 20, 300));
            oldTask.GetAwaiter().GetResult();
            Check(!inflight.IsLoaded && inflight.League == "" && !inflight.Refreshing,
                "In-flight old-league result is discarded");
            Check(inflight.Status.Contains("Test HC", StringComparison.Ordinal), "Status reflects the new league wait");
            inflight.RefreshIfDue();
            inflight.PendingRefresh.GetAwaiter().GetResult();
            Check(inflight.League == "test-hc" && inflight.TryByName("Exalted Orb")?.Exalted == 55,
                "Next refresh fetches and publishes the new league");
            lock (delays)
                Check(delays.Any(u => u.Contains("league=test-hc", StringComparison.Ordinal)),
                    "Discarded in-flight fetch does not block the new league request");
        }
        finally { Cleanup(path); Cleanup(inflightPath); }
    }

    private static void ScreenLeagues(PriceBook book, List<string> requests, int expectedAdditional)
    {
        var before = requests.Count;
        for (var i = 0; i < 20; i++) book.RefreshIfDue();
        Check(requests.Count == before + expectedAdditional, "Fresh same-league cache must not request poe.ninja");
    }

    private static void StashStackFormatting()
    {
        var path = TempCache();
        try
        {
            var now = Utc(20, 12);
            WriteCache(path, "test-sc", "Test SC", now);
            var prices = new PriceBook(path, null, () => now);
            var cfg = new StashValueSettings { Enabled = true, MinLabelEx = 1, HighlightMinEx = 5 };
            var item = new Poe2Live.ItemDetails(11, Poe2Live.Rarity.Normal, true, "Metadata/Items/Currency/Stack",
                "Exalted Orb", 0, [], Stack: 2);
            var slot = new Poe2Live.UiItemSlot(UiItemPanelKind.Stash, 51, item, 100, 100, 40, 40);
            var panels = StashValuation.Build(new Poe2Live.ItemPanelScan([slot], true), cfg,
                i => prices.TryByName(i.BaseName), prices.Format, 2);
            Check(panels.Count == 1 && panels[0].Labels.Single().Text == "40ex" && panels[0].Panel.Total == "40ex",
                "Stack totals use the compact Exalted format");
            var fresh = new RadarSettings();
            var old = JsonSerializer.Deserialize<RadarSettings>(
                """{"groundItems":{"highlightMinEx":123,"useCurrencyPriceTiers":true},"stashValue":{"highlightMinEx":77}}""",
                JsonSerializerOptions.Web)!;
            Check(fresh.GroundItems.HighlightAtDivine && fresh.StashValue.HighlightAtDivine &&
                !old.GroundItems.HighlightAtDivine && !old.StashValue.HighlightAtDivine &&
                old.GroundItems.HighlightMinEx == 123 && old.StashValue.HighlightMinEx == 77 &&
                PriceTierColors.GroundLabel(old.GroundItems, 100, false, 5, 100) == (false, 0xFF00F0FFu),
                "Fresh settings use Divine thresholds while legacy settings retain their Ex values and tiers");
            var ground = fresh.GroundItems;
            ground.UseCurrencyPriceTiers = true;
            Check(PriceTierColors.GroundLabel(ground, 100, false, 5, 100) == (true, 0u) &&
                PriceTierColors.GroundLabel(ground, 2000, false, 5, 100) == (true, 0u) &&
                PriceTierColors.GroundLabel(ground, 99, false, 5, 100) == (false, 0xFFFFD43Bu) &&
                PriceTierColors.GroundLabel(ground, 100, true, 5, 100) == (false, 0xFF8C8C8Cu),
                "Gold overrides higher tiers only for confident drops worth at least one Divine");
            Check(!PriceTierColors.Highlight(-1, false, 0, true, 1) &&
                !PriceTierColors.Highlight(double.NaN, false, 0, true, 1) &&
                !PriceTierColors.Highlight(4, false, 5, true, 1) && PriceTierColors.Highlight(5, false, 5, true, double.NaN),
                "Invalid prices never highlight and missing Divine rates fall back to Ex");
            var bag = slot with { Panel = UiItemPanelKind.Inventory, Item = item with { ItemAddr = 12, Stack = 1 } };
            var scan = new Poe2Live.ItemPanelScan([slot, bag], true);
            var divine = cfg with { HighlightAtDivine = true };
            var gold = StashValuation.Build(scan, divine, i => prices.TryByName(i.BaseName), prices.Format, 2, 40);
            Check(gold.Count == 2 && gold.All(p => p.Labels.Single().Highlight == (p.Panel.Panel == UiItemPanelKind.Stash) &&
                p.Panel.Top.Single().Highlight == p.Labels.Single().Highlight) &&
                StashValuation.Build(scan, divine, i => prices.TryByName(i.BaseName), prices.Format, 2, 20)
                    .All(p => p.Labels.Single().Highlight), "Stash and bag labels and top rows follow stack totals and rate changes");
            var unknown = slot with { Item = item with { ItemAddr = 12, BaseName = "Mystery Item" } };
            var none = StashValuation.Build(new Poe2Live.ItemPanelScan([unknown], true), cfg,
                i => prices.TryByName(i.BaseName), prices.Format, 2);
            Check(none.All(p => p.Panel.Priced == 0 && p.Panel.Exalted == 0 && p.Labels.Count == 0 && p.Panel.Top.Count == 0),
                "Unknown stack item is not given an invented price");
        }
        finally { Cleanup(path); }
    }
}
