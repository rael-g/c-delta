namespace Std;

public struct StringSplitEnumerator
{
    public string _remaining;
    public string _separator;
    public string _current;
    public StringSplitOptions _options;
    public bool _done;

    public readonly string Current => _current;

    public readonly StringSplitEnumerator GetEnumerator() => this;

    public bool MoveNext()
    {
        while (!_done)
        {
            ReadOnlySpan<byte> rest = _remaining;
            ReadOnlySpan<byte> wanted = _separator;
            int at = wanted.Length == 0 ? -1 : rest.IndexOf(wanted);
            string part = _remaining;
            if (at < 0)
            {
                _done = true;
            }
            else
            {
                part = Utf8.Trusted(rest.Slice(0, at));
                _remaining = Utf8.Trusted(rest.Slice(at + wanted.Length));
            }

            if ((_options & StringSplitOptions.TrimEntries) != 0)
            {
                part = part.Trim();
            }

            ReadOnlySpan<byte> bytes = part;
            if (bytes.Length > 0 || (_options & StringSplitOptions.RemoveEmptyEntries) == 0)
            {
                _current = part;
                return true;
            }
        }

        return false;
    }
}
