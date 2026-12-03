using CDelta;

struct Inner
{
    public short Left;
    public short Right;
}

struct Outer
{
    public int Id;
    public Inner Pair;
    public long Total;
}

static class Program
{
    static int Offsets<T>(int limit)
    {
        int total = 0;
        foreach (var field in TypeInfo.Of<T>().Fields)
        {
            if (field.Offset == 0) continue;
            if (total >= limit) break;
            total += field.Offset;
        }
        return total;
    }

    static int Indexed()
    {
        int total = 0;
        int i;
        for (i = 0; i < TypeInfo.Of<Outer>().Fields.Length; i++)
            total += TypeInfo.Of<Outer>().Fields[i].Type.Size;
        return total * 10 + i;
    }

    static int Nested()
    {
        int total = 0;
        foreach (var field in TypeInfo.Of<Outer>().Fields)
            foreach (var inner in field.Type.Fields)
                total += field.Offset + inner.Offset;
        return total;
    }

    static int Walk([Comptime] TypeInfo type)
    {
        if (type.Kind != TypeKind.Struct) return type.Size;
        int total = 0;
        foreach (var field in type.Fields)
            total += Walk(field.Type) + field.Name.Length;
        return total;
    }

    static int Around(int rounds)
    {
        int total = 0;
        for (int round = 0; round < rounds; round++)
            foreach (var field in TypeInfo.Of<Inner>().Fields)
                total += field.Type.Size;
        return total;
    }

    static unsafe long Sum([Comptime] TypeInfo type, byte* value)
    {
        if (type.Kind == TypeKind.Int)
        {
            if (type.Size == 2) return *(short*)value;
            if (type.Size == 4) return *(int*)value;
            return *(long*)value;
        }
        long total = 0;
        foreach (var field in type.Fields)
            total += Sum(field.Type, value + field.Offset);
        return total;
    }

    static unsafe int Main()
    {
        if (Offsets<Outer>(100) != 12) return 1;
        if (Offsets<Outer>(1) != 4) return 2;
        if (Indexed() != 163) return 3;
        if (Nested() != 10) return 4;
        if (Walk(TypeInfo.Of<Outer>()) != 36) return 5;
        if (Around(3) != 12) return 6;
        var record = new Outer { Id = 1, Pair = new Inner { Left = 2, Right = 3 }, Total = 4 };
        if (Sum(TypeInfo.Of<Outer>(), (byte*)&record) != 10) return 7;
        return 42;
    }
}
