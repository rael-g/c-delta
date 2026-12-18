namespace System;

/// <summary>A view of contiguous writable memory: a pointer and a length, owning nothing.</summary>
public readonly struct Span<T>
{
    private readonly nint _pointer;
    private readonly int _length;

    /// <summary>Makes a view of <c>array</c>.</summary>
    public Span(T[] array)
    {
    }

    /// <summary>Makes a view of <c>length</c> elements at <c>pointer</c>.</summary>
    public unsafe Span(void* pointer, int length)
    {
        _pointer = (nint)pointer;
        _length = length;
    }

    /// <summary>The number of elements.</summary>
    public int Length => _length;

    /// <summary>A reference to the element at <c>index</c>, bounds-checked.</summary>
    public ref T this[int index] => throw null;

    /// <summary>Returns a reference to the first element.</summary>
    public ref T GetPinnableReference() => throw null;

    /// <summary>Returns the view from <c>start</c> to the end, bounds-checked.</summary>
    public Span<T> Slice(int start) => throw null;

    /// <summary>Returns the view of <c>length</c> elements from <c>start</c>, bounds-checked.</summary>
    public Span<T> Slice(int start, int length) => throw null;

    /// <summary>Returns an enumerator over the elements.</summary>
    public Enumerator GetEnumerator() => throw null;

    /// <summary>Converts an array to a view of its elements.</summary>
    public static implicit operator Span<T>(T[] array) => throw null;

    /// <summary>Converts a span to a read-only view of the same elements.</summary>
    public static implicit operator ReadOnlySpan<T>(Span<T> span) => throw null;

    /// <summary>The enumerator of a span.</summary>
    public struct Enumerator
    {
        /// <summary>Advances to the next element and returns whether there is one.</summary>
        public bool MoveNext() => throw null;

        /// <summary>A reference to the current element.</summary>
        public ref T Current => throw null;
    }
}
