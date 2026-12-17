namespace Std;

/// <summary>The lines of a text as views, in order, without their endings.</summary>
public struct StringLineEnumerator
{
    private const byte LineFeed = (byte)'\n';
    private const byte CarriageReturn = (byte)'\r';

    /// <summary>State of the implementation; not part of the contract.</summary>
    internal string _remaining;
    /// <summary>State of the implementation; not part of the contract.</summary>
    internal string _current;

    /// <summary>The current line.</summary>
    public readonly string Current => _current;

    /// <summary>Returns the enumerator itself.</summary>
    public readonly StringLineEnumerator GetEnumerator() => this;

    /// <summary>Advances to the next line and returns whether there is one.</summary>
    public bool MoveNext()
    {
        ReadOnlySpan<byte> rest = _remaining;
        if (rest.Length == 0)
        {
            return false;
        }

        int end = 0;
        while (end < rest.Length && rest[end] != LineFeed && rest[end] != CarriageReturn)
        {
            end++;
        }

        int ending = 0;
        if (end < rest.Length)
        {
            ending = rest[end] == CarriageReturn && end + 1 < rest.Length && rest[end + 1] == LineFeed ? 2 : 1;
        }

        _current = Utf8.Trusted(rest.Slice(0, end));
        _remaining = Utf8.Trusted(rest.Slice(end + ending));
        return true;
    }
}
