using System;

namespace CDelta;

public readonly struct ParameterInfo
{
    public readonly ReadOnlySpan<byte> Name;

    public readonly TypeInfo Type;

    public readonly bool IsComptime;
}
