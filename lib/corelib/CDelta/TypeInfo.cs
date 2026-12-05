using System;

namespace CDelta;

public readonly struct TypeInfo
{
    public static TypeInfo Of<T>() => throw null;

    public readonly TypeKind Kind;

    public readonly ReadOnlySpan<byte> Name;

    public readonly ReadOnlySpan<byte> Namespace;

    public readonly bool Partial;

    public readonly SourceLocation Location;

    public readonly int Size;

    public readonly int Alignment;

    public readonly bool Signed;

    public readonly bool Flags;

    public readonly int Length;

    public readonly ReadOnlySpan<FieldInfo> Fields;

    public readonly ReadOnlySpan<EnumMemberInfo> Members;

    public readonly ReadOnlySpan<AttributeInfo> Attributes;

    public readonly ReadOnlySpan<MethodInfo> Methods;

    public readonly ReadOnlySpan<TypeInfo> TypeArguments;

    public TypeInfo? DeclaringType => throw null;

    public TypeInfo Element() => throw null;

    public bool Implements(Type interfaceType) => throw null;

    public ReadOnlySpan<MethodInfo> Implementation(Type interfaceType) => throw null;

    public static bool operator ==(TypeInfo left, TypeInfo right) => throw null;

    public static bool operator !=(TypeInfo left, TypeInfo right) => throw null;
}
