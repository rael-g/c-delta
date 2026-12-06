using System;

namespace Std;

public static unsafe partial class CInterop
{
    /// <summary>Returns the <c>length</c> elements of the flexible array member of <c>*value</c>, laid out as C places them; a struct without one, or with another element type, is a compile error.</summary>
    [CompileErrorAtCaller]
    public static Span<TElement> Flexible<TStruct, TElement>(TStruct* value, int length)
        where TStruct : unmanaged where TElement : unmanaged
    {
        if (Comptime(() => !EndsInFlexible(TypeInfo.Of<TStruct>(), TypeInfo.Of<TElement>())))
        {
            CompileError("CInterop.Flexible needs a struct whose flexible array member has this element type"u8);
        }

        return new Span<TElement>((byte*)value + Comptime(() => LastOffset(TypeInfo.Of<TStruct>())), length);
    }

    private static int LastOffset(TypeInfo type) => type.Fields[type.Fields.Length - 1].Offset;

    private static bool EndsInFlexible(TypeInfo type, TypeInfo element)
    {
        if (type.Fields.Length == 0)
        {
            return false;
        }

        TypeInfo last = type.Fields[type.Fields.Length - 1].Type;
        return last.Kind == TypeKind.Array && last.Length == 0 && last.Element() == element;
    }
}
