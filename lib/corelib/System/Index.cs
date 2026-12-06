namespace System;

/// <summary>A position in a sequence, from the start or from the end.</summary>
public readonly struct Index
{
    private readonly int _value;

    /// <summary>Makes an index of <c>value</c>, counted from the end when <c>fromEnd</c> is true.</summary>
    public Index(int value, bool fromEnd = false)
    {
        _value = fromEnd ? ~value : value;
    }

    /// <summary>Whether the index counts from the end.</summary>
    public bool IsFromEnd => _value < 0;

    /// <summary>The distance from the start, or from the end when <c>IsFromEnd</c>.</summary>
    public int Value => _value < 0 ? ~_value : _value;

    /// <summary>Returns the offset from the start in a sequence of <c>length</c> elements.</summary>
    public int GetOffset(int length) => IsFromEnd ? length - Value : Value;

    /// <summary>Converts an int to an index from the start.</summary>
    public static implicit operator Index(int value) => new Index(value);
}
