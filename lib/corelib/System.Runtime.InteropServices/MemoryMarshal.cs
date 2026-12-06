namespace System.Runtime.InteropServices;

/// <summary>Operations that build spans from references.</summary>
public static class MemoryMarshal
{
    /// <summary>Returns a span of <c>length</c> elements that starts at <c>reference</c>.</summary>
    public static Span<T> CreateSpan<T>(ref T reference, int length) => throw null;

    /// <summary>Returns a read-only span of <c>length</c> elements that starts at <c>reference</c>.</summary>
    public static ReadOnlySpan<T> CreateReadOnlySpan<T>(ref readonly T reference, int length) => throw null;
}
