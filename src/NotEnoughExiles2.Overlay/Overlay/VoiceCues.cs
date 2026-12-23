using System.Collections.Concurrent;
using System.Security;

namespace NotEnoughExiles2.Overlay;

/// <summary>Speaks short cues with the Windows voice (SAPI) on its own thread. Silent if speech is unavailable.</summary>
public sealed class VoiceCues
{
    private readonly BlockingCollection<string> _queue = new(boundedCapacity: 3);   // drop cues rather than lag behind
    private Thread? _thread;
    private string? _urgent;

    /// <summary>Safe from any thread. An urgent cue interrupts the current one and goes before the queue.</summary>
    public void Say(string text, int volume, bool urgent = false)
    {
        if (volume <= 0) return;
        lock (_queue)
            if (_thread == null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "voice" };
                _thread.Start();
            }
        if (urgent) Volatile.Write(ref _urgent, Markup(text, volume));
        _queue.TryAdd(urgent ? "" : Markup(text, volume));   // the empty entry only wakes an idle voice
    }

    /// <summary>SAPI markup. The cues are English; Windows falls back to the default voice without an English one.</summary>
    public static string Markup(string text, int volume) =>
        $"<volume level=\"{Math.Clamp(volume, 0, 100)}\"><lang langid=\"409\">{SecurityElement.Escape(text)}</lang></volume>";

    private void Run()
    {
        try
        {
            dynamic voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice", throwOnError: true)!)!;
            foreach (var markup in _queue.GetConsumingEnumerable())
            {
                SpeakUrgent();
                if (markup.Length == 0) continue;
                voice.Speak(markup, 8 | 1);   // SVSFIsXML | SVSFlagsAsync
                while (!(bool)voice.WaitUntilDone(50)) SpeakUrgent();
            }

            void SpeakUrgent()
            {
                if (Interlocked.Exchange(ref _urgent, null) is { } urgent)
                    voice.Speak(urgent, 8 | 2);   // SVSFIsXML | SVSFPurgeBeforeSpeak, waits until spoken
            }
        }
        catch (Exception ex) { Console.Error.WriteLine($"Voice cues unavailable: {ex.Message}"); }
    }
}
