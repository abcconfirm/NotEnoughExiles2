#nullable enable
using System.Globalization;
using System.Text.Json;
using POE2Radar.Core.Game;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Items;
using POE2Radar.Overlay.Pricing;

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
        var path = Path.Combine(Path.GetTempPath(), $"poe2radar-price-{Guid.NewGuid():N}.json");
        return path;
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
        try { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); } catch { }
    }

    private static void WriteCache(string path, string league, string? source, DateTime fetchedUtc,
        double exOrb = 20, double uniqueEx = 300, double exPerDivine = 150, double exPerChaos = 50, int version = 3)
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

    private static string FeedResponse(string url, double exOrb, double uniqueEx)
    {
        if (url.Contains("/economy/leagues", StringComparison.Ordinal))
            return """[{"id":"test-sc","name":"Test SC"},{"id":"test-hc","name":"Test HC"}]""";

        var rates = new Dictionary<string, double> { ["exalted"] = 1, ["divine"] = 1.0 / 128.0, ["chaos"] = 1.0 / 32.0 };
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
            return Task.FromResult(FeedResponse(url, ExaltedOrbEx, UniqueEx));
        }
    }

    public static void Run()
    {
        FormattingAndLookup();
        CacheExpiryRestartAndSingleFlight();
        FailureBackoffAndNoInventedPrices();
        LeagueSeparationAndInFlightDiscard();
        StashStackFormatting();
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
            var unknown = slot with { Item = item with { ItemAddr = 12, BaseName = "Mystery Item" } };
            var none = StashValuation.Build(new Poe2Live.ItemPanelScan([unknown], true), cfg,
                i => prices.TryByName(i.BaseName), prices.Format, 2);
            Check(none.All(p => p.Panel.Priced == 0 && p.Panel.Exalted == 0 && p.Labels.Count == 0 && p.Panel.Top.Count == 0),
                "Unknown stack item is not given an invented price");
        }
        finally { Cleanup(path); }
    }
}
