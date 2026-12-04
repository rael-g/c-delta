using System;

namespace CDelta;

public interface IAllocator
{
    Result<Span<byte>> Alloc(nuint size, nuint alignment);

    Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment);

    void Free(ReadOnlySpan<byte> memory);
}
