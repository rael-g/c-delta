using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal readonly record struct BitFieldPlace(int Unit, int Shift, int Width, int UnitSize);

internal static class BitFieldUnits
{
    private const int BitsPerByte = 8;

    public static BitFieldPlace[]? Place(Module module, StructDecl declaration)
    {
        var places = new BitFieldPlace[declaration.Fields.Count];
        int unit = -1;
        int used = 0;
        int size = 0;
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + i];
            if (field.BitWidth == FieldDecl.NoBits)
            {
                if (size > 0 && SizeOf(module.Types[field.Type.Index].Kind) < size)
                {
                    return null;
                }

                size = 0;
                continue;
            }

            int width = field.BitWidth;
            int current = SizeOf(module.Types[field.Type.Index].Kind);
            if (current == 0 || width == 0 || (size > 0 && current != size))
            {
                return null;
            }

            if (size == 0 || used + width > current * BitsPerByte)
            {
                unit++;
                used = 0;
                size = current;
            }

            places[i] = new BitFieldPlace(unit, used, width, size);
            used += width;
        }

        return places;
    }

    private static int SizeOf(TypeKind kind) => kind switch
    {
        TypeKind.Bool or TypeKind.I8 or TypeKind.U8 or TypeKind.CChar or TypeKind.CSChar or TypeKind.CUChar => sizeof(byte),
        TypeKind.I16 or TypeKind.U16 or TypeKind.CShort or TypeKind.CUShort => sizeof(short),
        TypeKind.I32 or TypeKind.U32 or TypeKind.CInt or TypeKind.CUInt => sizeof(int),
        TypeKind.I64 or TypeKind.U64 or TypeKind.CLongLong or TypeKind.CULongLong => sizeof(long),
        _ => 0,
    };
}
