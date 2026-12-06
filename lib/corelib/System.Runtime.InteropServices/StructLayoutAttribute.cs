using System;

namespace System.Runtime.InteropServices;

/// <summary>Sets the layout of a struct's fields.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class StructLayoutAttribute : Attribute
{
    /// <summary>The packing of the fields in bytes, as <c>#pragma pack</c> in C.</summary>
    public int Pack;
    /// <summary>The size of the struct in bytes.</summary>
    public int Size;

    /// <summary>Sets the layout to <c>layoutKind</c>.</summary>
    public StructLayoutAttribute(LayoutKind layoutKind)
    {
    }
}
