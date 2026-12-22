using System.Collections.Concurrent;
using System.Security;

namespace POE2Radar.Overlay;

/// <summary>Speaks short cues with the Windows voice (SAPI) on its own thread. Silent if speech is unavailable.</summary>
public sealed class VoiceCues
{
    private readonly BlockingCollection<string> _queue = new(boundedCapacity: 3);   // drop cues rather than lag behind
    private Thread? _thread;

    public void Say(string text, int volume)
    {
        if (volume <= 0) return;
        if (_thread == null)
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "voice" };
            _thread.Start();
        }
        _queue.TryAdd(Markup(text, volume));
    }

    /// <summary>SAPI markup. The cues are English; Windows falls back to the default voice without an English one.</summary>
    public static string Markup(string text, int volume) =>
        $"<volume level=\"{Math.Clamp(volume, 0, 100)}\"><lang langid=\"409\">{SecurityElement.Escape(text)}</lang></volume>";

    private void Run()
    {
        try
        {
            dynamic voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice", throwOnError: true)!)!;
            foreach (var markup in _queue.GetConsumingEnumerable()) voice.Speak(markup, 8);   // SVSFIsXML, waits until spoken
        }
        catch (Exception ex) { Console.Error.WriteLine($"Voice cues unavailable: {ex.Message}"); }
    }
}
