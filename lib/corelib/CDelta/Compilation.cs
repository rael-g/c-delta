using System;

namespace CDelta;

public readonly struct Compilation
{
    public readonly ReadOnlySpan<TypeInfo> Types;

    public readonly ReadOnlySpan<InputInfo> Inputs;

    public ReadOnlySpan<ReferenceInfo> References(TypeInfo type) => throw null;

    public ReadOnlySpan<ReferenceInfo> References(MethodInfo method) => throw null;
}
