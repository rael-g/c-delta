using System;

namespace CDelta;

public readonly struct AttributeInfo
{
    public readonly TypeInfo Type;

    public readonly ReadOnlySpan<ArgumentInfo> Arguments;

    public readonly ReadOnlySpan<ArgumentInfo> NamedArguments;

    public bool Is(Type attributeType) => throw null;
}
