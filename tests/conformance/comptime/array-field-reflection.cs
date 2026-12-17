using CDelta;

struct Frame
{
    public int Tag;
    public byte[] Data = new byte[5];
    public long[] Pair = [1, 2];

    public Frame()
    {
    }
}

static class P
{
    static int Main()
    {
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[1].Type.Kind != TypeKind.Array)) return 1;
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[1].Type.Length) != 5) return 2;
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[1].Type.Name.Length) != 0) return 3;
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[1].Type.Element().Size) != 1) return 4;
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[2].Type.Length) != 2) return 5;
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[2].Type.Element().Kind != TypeKind.Int)) return 6;
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[2].Offset) != 16) return 7;
        if (Comptime(() => TypeInfo.Of<Frame>().Fields[2].Type.Size) != 16) return 8;
        return 0;
    }
}
