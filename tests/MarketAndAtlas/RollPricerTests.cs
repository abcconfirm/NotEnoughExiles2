#nullable enable
using System.Net;
using System.Text.Json;
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Pricing;

internal static class RollPricerTests
{
    private const string Evasion = "UniqueLocalIncreasedEvasionAndEnergyShield8";   // 40-60%

    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private static RollProfile Mask(int evasion) =>
        RollPricer.Profile("The Three Dragons", [new ItemModRoll(Evasion, [evasion]), new ItemModRoll("NotARealMod", [5])])!;

    public static void Run()
    {
        var perfect = Mask(60);
        Check(perfect.Quality == 1 && perfect.Filters is [{ Min: 60 }] &&
              perfect.Filters[0].Templates.Contains("#% increased Evasion and Energy Shield"), "A perfect roll is searched exactly");
        Check(Mask(58) is { Quality: > 0.89 and < 0.91, Filters: [{ Min: 56, LooseMin: 52 }] }, "A high roll allows a tenth of its range");
        Check(Mask(50) is { Quality: 0.5, Filters.Length: 0 }, "An average roll needs no search");
        Check(RollPricer.Profile("X", [new ItemModRoll("NotARealMod", [1])]) is null, "Unknown mods give no profile");

        var both = RollPricer.Profile("The Three Dragons", [new ItemModRoll(Evasion, [60]), new ItemModRoll("UniqueAllResistances5", [20])])!;
        var oneOfTwo = RollPricer.Profile("The Three Dragons", [new ItemModRoll(Evasion, [60]), new ItemModRoll("UniqueAllResistances5", [12])])!;
        Check(!RollPricer.WorthSearching(perfect, 0.74, 5) && !RollPricer.WorthSearching(oneOfTwo, 0.74, 5), "One high roll on a cheap unique is ignored");
        Check(RollPricer.WorthSearching(both, 0.74, 5), "A cheap unique with every roll high is searched");
        Check(RollPricer.WorthSearching(oneOfTwo, 5, 5) && RollPricer.WorthSearching(oneOfTwo, 0.74, 0), "The limit is inclusive and zero disables it");
        Check(!RollPricer.WorthSearching(Mask(50), 100, 5), "Average rolls are never worth a search");

        // Every unique mod must survive low, middle and high rolls.
        using (var table = typeof(ItemModTranslator).Assembly.GetManifestResourceStream(typeof(ItemModTranslator).Assembly
            .GetManifestResourceNames().Single(n => n.EndsWith("poe2_unique_rolls.json")))!)
            foreach (var (id, range) in JsonSerializer.Deserialize<Dictionary<string, int[]>>(table)!)
                foreach (var share in new[] { 0, 0.5, 0.9, 1 })
                    RollPricer.Profile("X", [new ItemModRoll(id, range.Chunk(2).Select(r => (int)(r[0] + share * (r[1] - r[0]))).ToArray())]);

        var totals = new Queue<int>([12]);
        var sent = new List<string>();
        var limit = "";
        async Task<HttpResponseMessage> Send(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync();
            lock (sent) sent.Add(path + body);
            if (path.EndsWith("data/stats"))
                return Json(new { result = new[] { new { id = "explicit", entries = new[] {
                    new { id = "explicit.stat_1", text = "#% increased Evasion and Energy Shield" } } } } });
            if (path.Contains("/fetch/"))
                return Json(new { result = new object?[] { Listing("a", 1, "exalted"), Listing("a", 2, "exalted"), null,
                    Listing("b", 2, "chaos"), Listing("c", 1, "divine"), Listing("d", 1, "unknown-currency") } });
            if (limit.Length > 0) return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            var total = totals.Dequeue();
            return Json(new { id = "q", total, result = Enumerable.Range(0, Math.Min(total, 10)).Select(i => "r" + i) });
        }
        var pricer = new RollPricer(() => "Test League", c => c switch { "exalted" => 1, "chaos" => 10, "divine" => 300, _ => null }, Send);

        Check(pricer.Get(perfect, request: false) is null && sent.Count == 0, "Nothing is sent without a request");
        Check(pricer.Get(Mask(50), request: true) is null && sent.Count == 0, "Average rolls never search");
        var quote = Wait(pricer, perfect);
        Check(quote is { Exalted: 20, Listings: 12 }, "Median of one converted price per seller");
        Check(sent.Single(s => s.Contains("/search/")) is var search && search.Contains("Test%20League") &&
              search.Contains("explicit.stat_1") && search.Contains("\"min\":60"), "Search uses league, stat id and minimum");
        var count = sent.Count;
        Check(pricer.Get(perfect, request: true) == quote && sent.Count == count, "Quotes are cached");

        totals.Enqueue(0); totals.Enqueue(0);
        Check(Wait(pricer, Mask(58)) is { Exalted: null, Listings: 0 } && sent.Count(s => s.Contains("\"min\":52")) == 1,
            "Rare rolls retry once with a wider range, then report no similar listing");

        // Twenty different uniques at once must stay inside the limiter's first window.
        var burstSearches = 0;
        var burst = new RollPricer(() => "Test League", _ => 1, async request =>
        {
            if (request.RequestUri!.AbsolutePath.Contains("/search/")) Interlocked.Increment(ref burstSearches);
            return await Send(request);
        });
        lock (totals) for (var i = 0; i < 20; i++) totals.Enqueue(12);
        for (var i = 0; i < 20; i++) burst.Get(perfect with { Name = "Unique " + i, Key = "Unique " + i }, request: true);
        Thread.Sleep(1500);
        Check(burstSearches == 3, "A burst of twenty uniques sends three searches, then waits");

        limit = "429";
        var blocked = new RollPricer(() => "Test League", _ => 1, Send);
        blocked.Get(perfect, request: true, urgent: true);
        Check(SpinWait.SpinUntil(() => !blocked.IsPending(perfect), 5000), "A refused search ends");
        count = sent.Count;
        blocked.Get(Mask(59), request: true);
        Thread.Sleep(600);
        Check(sent.Count == count && blocked.Get(perfect, request: true) is null, "Searches pause after a 429");
    }

    private static RollQuote? Wait(RollPricer pricer, RollProfile profile)
    {
        RollQuote? quote = null;
        SpinWait.SpinUntil(() => { Thread.Sleep(10); return (quote = pricer.Get(profile, request: true)) != null; }, 5000);
        return quote;
    }

    private static object Listing(string seller, double amount, string currency) =>
        new { listing = new { account = new { name = seller }, price = new { amount, currency } } };

    private static HttpResponseMessage Json(object value) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value)) };
}
