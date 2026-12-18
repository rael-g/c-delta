using System;

namespace CDelta;

/// <summary>A comptime description of a type; it exists only at comptime.</summary>
public readonly struct TypeInfo
{
    /// <summary>Returns the description of <c>T</c>.</summary>
    public static TypeInfo Of<T>() => throw null;

    /// <summary>The kind of the type.</summary>
    public readonly TypeKind Kind;

    /// <summary>The name of the type; a constructed type has the name of its definition.</summary>
    public readonly ReadOnlySpan<byte> Name;

    /// <summary>The namespace of the type, empty for the global namespace.</summary>
    public readonly ReadOnlySpan<byte> Namespace;

    /// <summary>Whether the type is declared <c>partial</c>.</summary>
    public readonly bool Partial;

    /// <summary>Where the type's name is written, empty for a type with no source.</summary>
    public readonly SourceLocation Location;

    /// <summary>The size of the type in bytes.</summary>
    public readonly int Size;

    /// <summary>The alignment of the type in bytes.</summary>
    public readonly int Alignment;

    /// <summary>Whether an integer type is signed.</summary>
    public readonly bool Signed;

    /// <summary>Whether an enum is declared with <c>[Flags]</c>.</summary>
    public readonly bool Flags;

    /// <summary>The number of elements of an array type, and 0 for every other kind.</summary>
    public readonly int Length;

    /// <summary>The instance fields in declaration order.</summary>
    public readonly ReadOnlySpan<FieldInfo> Fields;

    /// <summary>The members of an enum, or the tag values of a union.</summary>
    public readonly ReadOnlySpan<EnumMemberInfo> Members;

    /// <summary>The applications of attribute classes declared outside the corelib.</summary>
    public readonly ReadOnlySpan<AttributeInfo> Attributes;

    /// <summary>The methods declared in the type, of every visibility; constructors, operators and generic methods are not listed.</summary>
    public readonly ReadOnlySpan<MethodInfo> Methods;

    /// <summary>The generic methods declared in the type, listed apart so a hook can refuse them; <c>As</c> on one is an error.</summary>
    public readonly ReadOnlySpan<MethodInfo> GenericMethods;

    /// <summary>The interfaces a struct or an interface lists in its declaration, in order.</summary>
    public readonly ReadOnlySpan<TypeInfo> Interfaces;

    /// <summary>The type arguments of a constructed generic struct, nullable or span.</summary>
    public readonly ReadOnlySpan<TypeInfo> TypeArguments;

    /// <summary>The type that declares this nested type, or null.</summary>
    public TypeInfo? DeclaringType => throw null;

    /// <summary>The type a pointer points to, or the element of a span, array or optional; any other kind is an error.</summary>
    public TypeInfo Element() => throw null;

    /// <summary>Describes the signature of a delegate or function pointer as a non-static method named <c>Invoke</c>; any other kind is an error.</summary>
    public MethodInfo Invoke() => throw null;

    /// <summary>Returns whether the type implements <c>interfaceType</c>, directly or through another interface.</summary>
    public bool Implements(Type interfaceType) => throw null;

    /// <summary>Returns, for each method of <c>interfaceType</c> in declaration order, the method that implements it for this type.</summary>
    public ReadOnlySpan<MethodInfo> Implementation(Type interfaceType) => throw null;

    /// <summary>Returns whether two descriptions are the same type.</summary>
    public static bool operator ==(TypeInfo left, TypeInfo right) => throw null;

    /// <summary>Returns whether two descriptions are different types.</summary>
    public static bool operator !=(TypeInfo left, TypeInfo right) => throw null;
}
