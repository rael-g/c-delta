namespace Std;

/// <summary>The parts of a text between separators, as views, in order.</summary>
public struct StringSplitEnumerator
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    internal string _remaining;
    /// <summary>State of the implementation; not part of the contract.</summary>
    internal string _separator;
    /// <summary>State of the implementation; not part of the contract.</summary>
    internal string _current;
    /// <summary>State of the implementation; not part of the contract.</summary>
    internal StringSplitOptions _options;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private bool _done;

    /// <summary>The current part.</summary>
    public readonly string Current => _current;

    /// <summary>Returns the enumerator itself.</summary>
    public readonly StringSplitEnumerator GetEnumerator() => this;

    /// <summary>Advances to the next part and returns whether there is one.</summary>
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
