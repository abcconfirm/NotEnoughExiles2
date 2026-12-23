using System.Text;

namespace NotEnoughExiles2.Overlay;

public sealed class ConsoleLog
{
    public sealed record Line(long Sequence, bool Error, string Text);
    public static ConsoleLog Session { get; } = new();

    private readonly Line?[] _lines = new Line[1000];
    private long _sequence;

    public TextWriter Output { get; }
    public TextWriter Error { get; }

    public ConsoleLog()
    {
        Output = TextWriter.Synchronized(new Writer(this, false));
        Error = TextWriter.Synchronized(new Writer(this, true));
    }

    private void Append(bool error, string text)
    {
        var line = new Line(Interlocked.Increment(ref _sequence), error, text);
        ref var slot = ref _lines[line.Sequence % _lines.Length];
        // A delayed writer must not overwrite a newer line after the ring wraps.
        var prior = Volatile.Read(ref slot);
        while (prior == null || prior.Sequence < line.Sequence)
        {
            var found = Interlocked.CompareExchange(ref slot, line, prior);
            if (ReferenceEquals(found, prior)) break;
            prior = found;
        }
    }

    public List<Line> ReadAfter(long after)
    {
        var last = Volatile.Read(ref _sequence);
        var result = new List<Line>();
        var i = Math.Max(after, Math.Max(0, last - _lines.Length));
        while (i < last)
        {
            i++;
            var line = Volatile.Read(ref _lines[i % _lines.Length]);
            if (line?.Sequence != i) break; // Still being published or just evicted. Retry next poll.
            result.Add(line);
        }
        return result;
    }

    private sealed class Writer(ConsoleLog log, bool error) : TextWriter
    {
        private const int MaxLength = 8192;
        private readonly StringBuilder _partial = new();
        private bool _afterCr;

        public override Encoding Encoding => Encoding.UTF8;
        public override void Write(char value) => Write(new ReadOnlySpan<char>(in value));
        public override void Write(string? value) => Write(value.AsSpan());

        public override void WriteLine(string? value)
        {
            // Most calls already have a complete immutable line. Keep it without copying.
            if (_partial.Length == 0 && value is { Length: <= MaxLength } && !value.AsSpan().ContainsAny('\r', '\n'))
            {
                _afterCr = false;
                Emit(value);
            }
            else base.WriteLine(value);
        }

        public override void Write(ReadOnlySpan<char> value)
        {
            try
            {
                foreach (var c in value)
                {
                    var skip = _afterCr && c == '\n';
                    _afterCr = c == '\r';
                    if (skip) continue;
                    if (c is '\r' or '\n') Emit();
                    else
                    {
                        if (_partial.Length == MaxLength) Emit(); // Bound even unterminated output.
                        _partial.Append(c);
                    }
                }
            }
            catch { /* Diagnostics must never interrupt the overlay. */ }
        }

        public override void Flush()
        {
            if (_partial.Length > 0) Emit();
        }

        private void Emit(string? line = null)
        {
            try { log.Append(error, line ?? _partial.ToString()); }
            catch { /* Best effort, including explicit flushes. */ }
            _partial.Clear();
        }
    }
}
