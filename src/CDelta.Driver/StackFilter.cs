using System.Text;

namespace CDelta.Driver;

public sealed class StackFilter(StackResolver resolver, Stream output)
{
    private const string HeaderStart = "stack ";
    private const string FrameStart = "  #";

    private readonly StringBuilder _line = new();
    private readonly List<string> _frames = [];
    private string? _header;
    private bool _passing;

    public static string Apply(StackResolver resolver, string text)
    {
        using var output = new MemoryStream();
        var filter = new StackFilter(resolver, output);
        filter.Write(Encoding.UTF8.GetBytes(text));
        filter.Complete();
        return Encoding.UTF8.GetString(output.ToArray());
    }

    public void Write(ReadOnlySpan<byte> bytes)
    {
        foreach (byte item in bytes)
        {
            Take((char)item);
        }

        output.Flush();
    }

    public void Complete()
    {
        if (_line.Length > 0)
        {
            string rest = _line.ToString();
            _line.Clear();
            Flush();
            Emit(rest);
        }

        Flush();
        output.Flush();
    }

    private void Take(char item)
    {
        if (_passing)
        {
            output.WriteByte((byte)item);
            _passing = item != '\n';
            return;
        }

        if (item == '\n')
        {
            End(_line.ToString().TrimEnd('\r'), _line.ToString());
            _line.Clear();
            return;
        }

        _line.Append(item);
        string start = _header is null ? HeaderStart : FrameStart;
        if (_line.Length <= start.Length && start[_line.Length - 1] != item)
        {
            Flush();
            if (_line.Length > HeaderStart.Length || !HeaderStart.StartsWith(_line.ToString(), StringComparison.Ordinal))
            {
                Emit(_line.ToString());
                _line.Clear();
                _passing = true;
            }
        }
    }

    private void End(string line, string written)
    {
        if (_header is not null && StackResolver.IsFrame(line))
        {
            _frames.Add(line);
            return;
        }

        Flush();
        if (StackResolver.IsHeader(line))
        {
            _header = line;
            return;
        }

        Emit(written + "\n");
    }

    private void Flush()
    {
        if (_header is null)
        {
            return;
        }

        string resolved = resolver.Resolve(_header, _frames);
        _header = null;
        _frames.Clear();
        output.Write(Encoding.UTF8.GetBytes(resolved));
    }

    private void Emit(string bytes) => output.Write(Encoding.Latin1.GetBytes(bytes));
}
