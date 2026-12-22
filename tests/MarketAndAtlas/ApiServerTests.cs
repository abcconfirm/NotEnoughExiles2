using System.Net;
using System.Net.Http.Json;
using POE2Radar.Overlay;
using POE2Radar.Overlay.Config;
using POE2Radar.Overlay.Web;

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
