using System;

namespace CDelta;

/// <summary>The view of the whole program that a compilation hook reads.</summary>
public readonly struct Compilation
{
    /// <summary>The structs, enums, unions and interfaces the package declares, in source order; a static class is a struct with no fields.</summary>
    public readonly ReadOnlySpan<TypeInfo> Types;

    /// <summary>The files of the package's input items, in item order.</summary>
    public readonly ReadOnlySpan<InputInfo> Inputs;

    /// <summary>Every use of <c>type</c> in the package's sources, in source order.</summary>
    public ReadOnlySpan<ReferenceInfo> References(TypeInfo type) => throw null;

    /// <summary>Every use of <c>method</c> in the package's sources, in source order.</summary>
    public ReadOnlySpan<ReferenceInfo> References(MethodInfo method) => throw null;
}
