using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal readonly record struct BitFieldUnit(int Offset, int Size, TypeId Declared);

internal readonly record struct BitFieldPiece(int Unit, int Shift, int Width, int ValueShift);

internal sealed record BitFieldLayout(IReadOnlyList<BitFieldUnit> Units, IReadOnlyList<BitFieldPiece[]> Pieces);

internal static class BitFieldUnits
{
    private const int BitsPerByte = 8;

    public static bool HasBitFields(Module module, StructDecl declaration)
    {
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            if (IsBitField(module.Fields[declaration.Fields.Start + i]))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsBitField(FieldDecl field) => field.BitWidth != FieldDecl.NoBits || field.BitOffset != FieldDecl.NoBitOffset;

    public static BitFieldLayout? Place(Module module, StructDecl declaration)
    {
        var units = new List<BitFieldUnit>();
        var pieces = new BitFieldPiece[declaration.Fields.Count][];
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + i];
            if (field.BitWidth == FieldDecl.NoBits)
            {
                pieces[i] = [];
                continue;
            }

            TypeId declared = Declared(module, field.Type);
            int size = SizeOf(module.Types[declared.Index].Kind);
            if (size == 0)
            {
                return null;
            }

            pieces[i] = Cover(units, declared, size, field.BitOffset, field.BitWidth, declaration.Size);
        }

        return new BitFieldLayout(units, pieces);
    }

    private static BitFieldPiece[] Cover(List<BitFieldUnit> units, TypeId declared, int typeSize, int bit, int width, int structSize)
    {
        int offset = bit / (typeSize * BitsPerByte) * typeSize;
        if (Holds(offset, typeSize, bit, width, structSize))
        {
            return [Piece(units, new BitFieldUnit(offset, typeSize, declared), bit, width, 0)];
        }

        for (int size = sizeof(byte); size <= sizeof(long); size *= 2)
        {
            int narrowed = Math.Min(bit / BitsPerByte, structSize - size);
            if (narrowed >= 0 && Holds(narrowed, size, bit, width, structSize))
            {
                return [Piece(units, new BitFieldUnit(narrowed, size, TypeId.None), bit, width, 0)];
            }
        }

        var split = new List<BitFieldPiece>();
        for (int done = 0; done < width;)
        {
            int at = bit + done;
            int taken = Math.Min(width - done, BitsPerByte - (at % BitsPerByte));
            split.Add(Piece(units, new BitFieldUnit(at / BitsPerByte, sizeof(byte), TypeId.None), at, taken, done));
            done += taken;
        }

        return [.. split];
    }

    private static bool Holds(int offset, int size, int bit, int width, int structSize) =>
        offset + size <= structSize && offset * BitsPerByte <= bit && bit + width <= (offset + size) * BitsPerByte;

    private static BitFieldPiece Piece(List<BitFieldUnit> units, BitFieldUnit unit, int bit, int width, int valueShift)
    {
        int index = units.FindIndex(other => other.Offset == unit.Offset && other.Size == unit.Size);
        if (index < 0)
        {
            index = units.Count;
            units.Add(unit);
        }

        return new BitFieldPiece(index, bit - (unit.Offset * BitsPerByte), width, valueShift);
    }

    private static TypeId Declared(Module module, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        return node.Kind == TypeKind.Enum ? module.Enums[node.A].Underlying : type;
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
