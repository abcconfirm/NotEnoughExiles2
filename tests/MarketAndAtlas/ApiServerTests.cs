using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NotEnoughExiles2.Overlay;
using NotEnoughExiles2.Overlay.Config;
using NotEnoughExiles2.Overlay.Web;

/// <summary>The settings window's server works on its own free port and never on a fixed one.</summary>
internal static class ApiServerTests
{
    public static void Run(Action<bool, string> check)
    {
        static ApiServer Create() => new(() => null!, new RadarSettings(), () => [], _ => { }, () => { }, null!, null!, null!, () => [], () => []);
        using var first = Create();
        using var second = Create();
        first.Start();
        second.Start();
        check(first.Address != second.Address && new Uri(first.Address) is { Port: not 7777, IsLoopback: true }, "every start picks a free port");
        using var http = new HttpClient();
        check(http.GetStringAsync(second.Address).GetAwaiter().GetResult().Contains("<html"), "the window finds the dashboard");

        var catalog = http.GetFromJsonAsync<JsonElement>(first.Address + "api/waystone-ratings").Result;
        var mods = catalog.GetProperty("mods").EnumerateArray().ToDictionary(m => m.GetProperty("id").GetString());
        check(mods.Values.Count(m => m.GetProperty("ratings").GetArrayLength() > 0) >= 300 &&
            mods["MapMonsterPhysicalReflection"].GetProperty("ratings").EnumerateArray().Select(v => v.GetString()).SequenceEqual(["Dangerous"]) &&
            mods["TowerDroppedItemQuantityIncrease1"].GetProperty("ratings")[0].GetString() == "Good" &&
            catalog.GetProperty("colors").GetProperty("Dangerous").GetString() == "#FF7777",
            "Dashboard offers hundreds of defaults and excludes hidden secondary rewards");

        var oldConfig = JsonSerializer.Deserialize<RadarSettings>(
            """{"navMenuCorner":"BottomRight","fpsCap":45,"autoRadar":{"enabled":true}}""", JsonSerializerOptions.Web);
        check(oldConfig is { FpsCap: 45, AutoRadar.Enabled: true } &&
            !JsonSerializer.Serialize(oldConfig, JsonSerializerOptions.Web).Contains("navMenuCorner"),
            "Old corner preferences are ignored without losing radar settings");

        var snapshot = RadarState.Empty with
        {
            AreaHash = 42, InGame = true,
            NavTargets = [new NavTarget("e:5", "Altar", default, "Ritual", true)],
            RouteOrder = ["e:5"]
        };
        var selected = new List<(string Id, int Slot)> { ("e:5", 0) };
        var installs = new List<string>();
        using var nav = new ApiServer(() => snapshot, new RadarSettings(), () => selected,
            id => selected.Add((id, selected.Count)), selected.Clear, null!, null!, null!, () => [], () => [],
            installUpdate: version => { installs.Add(version); return true; });
        nav.Start();
        var navUrl = nav.Address + "api/nav";
        var data = http.GetFromJsonAsync<JsonElement>(navUrl).GetAwaiter().GetResult();
        check(data.GetProperty("targets")[0].GetProperty("name").GetString() == "Altar" &&
            data.GetProperty("order")[0].GetString() == "e:5" && data.GetProperty("colors")[0].GetString() == "#33E566",
            "Dashboard exposes the current route order and overlay palette");
        using var stale = http.PostAsJsonAsync(navUrl, new { clear = true, areaHash = 41 }).GetAwaiter().GetResult();
        check(stale.IsSuccessStatusCode && selected.Count == 1, "Previous area clicks cannot clear the new selection");
        using var clear = http.PostAsJsonAsync(navUrl, new { clear = true, areaHash = 42 }).GetAwaiter().GetResult();
        check(clear.IsSuccessStatusCode && selected.Count == 0, "Dashboard clears the current route");
        using var toggle = http.PostAsJsonAsync(navUrl, new { toggle = "e:5" }).GetAwaiter().GetResult();
        check(toggle.IsSuccessStatusCode && selected is [("e:5", 0)], "Existing navigation commands remain compatible");
        HttpStatusCode Post(string origin, string type, string url = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url ?? navUrl)
            { Content = new StringContent("""{"clear":true}""", null, type) };
            request.Headers.Add("Origin", origin);
            using var response = http.Send(request);
            return response.StatusCode;
        }
        var own = nav.Address.TrimEnd('/');
        check(Post("https://example.com", "application/json") == HttpStatusCode.Forbidden &&
            Post(own, "text/plain") == HttpStatusCode.Forbidden && selected.Count == 1, "Other websites cannot change settings");
        check(Post(own, "application/json") == HttpStatusCode.OK && selected.Count == 0, "The dashboard's own origin can write");
        var update = nav.Address + "api/update?version=v2.0.0";
        using var getUpdate = http.GetAsync(update).GetAwaiter().GetResult();
        check(getUpdate.StatusCode == HttpStatusCode.MethodNotAllowed &&
            Post("https://example.com", "application/json", update) == HttpStatusCode.Forbidden &&
            Post(own, "text/plain", update) == HttpStatusCode.Forbidden && installs.Count == 0,
            "Update requires a trusted JSON POST");
        check(Post(own, "application/json", update) == HttpStatusCode.Accepted && installs is ["v2.0.0"] &&
            Post(own, "application/json", first.Address + "api/update?version=v2.0.0") == HttpStatusCode.Forbidden,
            "Only the matching dashboard can request the displayed version");

        var searchUrl = nav.Address + "api/atlas-search";
        HttpStatusCode Search(object input) => http.PostAsJsonAsync(searchUrl, input).GetAwaiter().GetResult().StatusCode;
        check(Search(new { query = "sun", gridX = -2, gridY = 3 }) == HttpStatusCode.OK &&
            nav.MapSearch.Current.Target == (-2, 3), "Search accepts a signed grid pair");
        using var foreign = new HttpRequestMessage(HttpMethod.Post, searchUrl) { Content = JsonContent.Create(new { query = "" }) };
        foreign.Headers.Add("Origin", "https://example.com");
        check(http.Send(foreign).StatusCode == HttpStatusCode.Forbidden &&
            http.GetAsync(searchUrl).Result.StatusCode == HttpStatusCode.MethodNotAllowed, "Search requires trusted POST");
        check(Search(new { }) == HttpStatusCode.BadRequest &&
            Search(new { query = new string('a', 97) }) == HttpStatusCode.BadRequest &&
            Search(new { query = "sun", extra = new string('a', 1100) }) == HttpStatusCode.BadRequest &&
            Search(new { query = "sun", gridX = 0 }) == HttpStatusCode.BadRequest &&
            Search(new { query = "", gridX = 0, gridY = 0 }) == HttpStatusCode.BadRequest &&
            Search(new { query = "sun", gridX = int.MinValue, gridY = 1 }) == HttpStatusCode.BadRequest &&
            Search(new { query = "sun", gridX = 1, gridY = 0.1 }) == HttpStatusCode.BadRequest,
            "Missing, oversized or inconsistent search input rejected");
        var search = http.GetFromJsonAsync<JsonElement>(nav.Address + "api/atlas?search=1").Result;
        check(search.GetProperty("query").GetString() == "sun" && search.GetProperty("gridX").GetInt32() == -2 &&
            Search(new { query = "" }) == HttpStatusCode.OK && nav.MapSearch.Current.Target == null,
            "Rejected edits preserve the target and a trusted clear removes it");

        var log = new ConsoleLog();
        log.Output.Write("par");
        log.Error.WriteLine("error");
        log.Output.Write('t');
        log.Output.Write("ial\r");
        log.Output.WriteLine("\nnext\nlast");
        check(log.ReadAfter(0) is [{ Error: true, Text: "error" }, { Error: false, Text: "partial" },
            { Text: "next" }, { Text: "last" }], "Separate streams, partial lines and CRLF across writes");
        Parallel.For(0, 1000, i => (i % 2 == 0 ? log.Output : log.Error).WriteLine(i));
        var lines = log.ReadAfter(1);
        check(lines.Count == 1000 && lines.Select(l => l.Text).Distinct().Count() == 1000 &&
            lines.Select((l, i) => l.Sequence == i + 5 && l.Error == (int.Parse(l.Text) % 2 != 0)).All(ok => ok),
            "Concurrent lines remain ordered and bounded even when the cursor has expired");
        check(log.ReadAfter(1003) is [{ Sequence: 1004 }] && log.ReadAfter(1004).Count == 0, "Exclusive cursor");
        log.Output.WriteLine();
        log.Output.Write(new string('x', 8193));
        log.Output.Flush();
        check(log.ReadAfter(1004) is [{ Text: "" }, { Text.Length: 8192 }, { Text: "x" }],
            "Blank lines and oversized partial writes survive a flush");

        var url = first.Address + "api/console";
        ConsoleLog.Session.Output.WriteLine("start");
        var start = http.GetFromJsonAsync<ConsoleLog.Line[]>(url).GetAwaiter().GetResult().Last();
        ConsoleLog.Session.Error.WriteLine("<error>");
        check(start.Text == "start" && http.GetFromJsonAsync<ConsoleLog.Line[]>($"{url}?after={start.Sequence}")
            .GetAwaiter().GetResult() is [{ Error: true, Text: "<error>" }], "Console endpoint returns only newer lines");
        using var post = http.PostAsync(url, null).GetAwaiter().GetResult();
        check(post.StatusCode == HttpStatusCode.MethodNotAllowed, "Console endpoint is read-only");
    }
}
