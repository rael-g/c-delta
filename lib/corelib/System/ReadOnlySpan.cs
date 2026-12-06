namespace System;

/// <summary>A read-only view of contiguous memory: a pointer and a length, owning nothing.</summary>
public readonly struct ReadOnlySpan<T>
{
    private readonly nint _pointer;
    private readonly int _length;

    /// <summary>Makes a view of <c>array</c>.</summary>
    public ReadOnlySpan(T[] array)
    {
    }

    /// <summary>Makes a view of <c>length</c> elements at <c>pointer</c>.</summary>
    public unsafe ReadOnlySpan(void* pointer, int length)
    {
        _pointer = (nint)pointer;
        _length = length;
    }

    /// <summary>The number of elements.</summary>
    public int Length => _length;

    /// <summary>The element at <c>index</c>, bounds-checked.</summary>
    public ref readonly T this[int index] => throw null;

    /// <summary>Returns a reference to the first element.</summary>
    public ref readonly T GetPinnableReference() => throw null;

    /// <summary>Returns the view from <c>start</c> to the end, bounds-checked.</summary>
    public ReadOnlySpan<T> Slice(int start) => throw null;

    /// <summary>Returns the view of <c>length</c> elements from <c>start</c>, bounds-checked.</summary>
    public ReadOnlySpan<T> Slice(int start, int length) => throw null;

    /// <summary>Returns an enumerator over the elements.</summary>
    public Enumerator GetEnumerator() => throw null;

    /// <summary>Converts an array to a view of its elements.</summary>
    public static implicit operator ReadOnlySpan<T>(T[] array) => throw null;

    /// <summary>A view of no elements.</summary>
    public static ReadOnlySpan<T> Empty => throw null;

    /// <summary>The enumerator of a read-only span.</summary>
    public struct Enumerator
    {
        /// <summary>Advances to the next element and returns whether there is one.</summary>
        public bool MoveNext() => throw null;

        /// <summary>The current element.</summary>
        public ref readonly T Current => throw null;
    }
}
