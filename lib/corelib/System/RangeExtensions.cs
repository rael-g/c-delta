namespace System;

/// <summary>Makes a range of constant bounds enumerable.</summary>
public static class RangeExtensions
{
    /// <summary>Returns an enumerator over the integers of <c>range</c>.</summary>
    public static RangeEnumerator GetEnumerator(this Range range) => throw null;
}

/// <summary>The enumerator of a range.</summary>
public struct RangeEnumerator
{
    private int _current;
    private int _end;

    /// <summary>The current integer.</summary>
    public int Current => _current;

    /// <summary>Advances to the next integer and returns whether there is one.</summary>
    public bool MoveNext() => throw null;
}
