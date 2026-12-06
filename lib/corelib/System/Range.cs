namespace System;

/// <summary>A pair of indexes that selects a part of a sequence.</summary>
public readonly struct Range
{
    private readonly Index _start;
    private readonly Index _end;

    /// <summary>Makes a range from <c>start</c> to <c>end</c>.</summary>
    public Range(Index start, Index end)
    {
        _start = start;
        _end = end;
    }

    /// <summary>The first position, included.</summary>
    public Index Start => _start;

    /// <summary>The last position, excluded.</summary>
    public Index End => _end;
}
