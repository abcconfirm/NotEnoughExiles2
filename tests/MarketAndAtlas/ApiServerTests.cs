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
    }
}
