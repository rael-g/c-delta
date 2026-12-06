using System;

namespace CDelta;

/// <summary>The interface every allocator implements; allocation failure is an error value, never a panic.</summary>
public interface IAllocator
{
    /// <summary>Allocates <c>size</c> bytes aligned to <c>alignment</c>, a power of two, or returns an error when memory runs out.</summary>
    Result<Span<byte>> Alloc(nuint size, nuint alignment);

    /// <summary>Resizes <c>memory</c> to <c>size</c> bytes at <c>alignment</c> and returns the resulting span, or an error when memory runs out.</summary>
    Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment);

    /// <summary>Gives back <c>memory</c>, which must be exactly the span <c>Alloc</c> or <c>Resize</c> returned.</summary>
    void Free(ReadOnlySpan<byte> memory);
}
