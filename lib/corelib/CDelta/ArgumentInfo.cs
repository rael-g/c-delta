using System;

namespace CDelta;

public readonly struct ArgumentInfo
{
    public readonly ReadOnlySpan<byte> Name;

    public readonly TypeInfo Type;

    public T Value<T>() => throw null;
}
