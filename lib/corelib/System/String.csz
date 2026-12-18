namespace System;

/// <summary>Text: a read-only view of UTF-8 bytes, a pointer and a length, that owns nothing and is never null.</summary>
public readonly unsafe struct String
{
    private readonly byte* _pointer;
    private readonly int _length;

    /// <summary>The bytes of the text; every position and count goes through them.</summary>
    public ReadOnlySpan<byte> Bytes => throw null;

    /// <summary>Returns the <c>count</c> bytes from byte offset <c>start</c>, bounds-checked, with no check that it splits on a character.</summary>
    public String Slice(int start, int count) => throw null;

    /// <summary>Declared so that a use binds; every reference to it is rejected, use <c>Bytes.Length</c>.</summary>
    public int Length => throw null;

    /// <summary>Declared so that a use binds; every reference to it is rejected, use <c>Bytes</c>.</summary>
    public byte this[int index] => throw null;

    /// <summary>Declared so that a use binds; every reference to it is rejected.</summary>
    public int IndexOf(String value) => throw null;

    /// <summary>Declared so that a use binds; every reference to it is rejected, use <c>Slice</c>.</summary>
    public String Substring(int start) => throw null;

    /// <summary>Declared so that a use binds; every reference to it is rejected, use <c>Slice</c>.</summary>
    public String Substring(int start, int length) => throw null;

    /// <summary>Declared so that a use binds; every reference to it is rejected, use <c>EnumerateRunes().Count()</c>.</summary>
    public int Count() => throw null;

    /// <summary>Returns an enumerator over the runes of the text.</summary>
    public System.Text.StringRuneEnumerator GetEnumerator() => throw null;

    /// <summary>Returns an enumerator over the runes of the text, the way into the std's query operators.</summary>
    public System.Text.StringRuneEnumerator EnumerateRunes() => throw null;

    /// <summary>Returns whether two texts have the same bytes.</summary>
    public static bool operator ==(String left, String right) => throw null;

    /// <summary>Returns whether two texts differ in their bytes.</summary>
    public static bool operator !=(String left, String right) => throw null;

    /// <summary>Converts a constant text to a pointer to its bytes, NUL-terminated for C.</summary>
    public static implicit operator byte*(String value) => throw null;

    /// <summary>Converts a text to its bytes.</summary>
    public static implicit operator ReadOnlySpan<byte>(String value) => throw null;
}
