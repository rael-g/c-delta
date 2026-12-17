using CDelta;

struct Secret
{
    int _code;
    private long _seed;
    public int Open;

    public Secret(int code, long seed)
    {
        _code = code;
        _seed = seed;
        Open = 0;
    }

    public int Code() => _code;
}

static class P
{
    static int Main()
    {
        if (Comptime(() => TypeInfo.Of<Secret>().Fields.Length) != 3) return 1;
        if (Comptime(() => TypeInfo.Of<Secret>().Fields[0].Name.Length) != 5) return 2;
        if (Comptime(() => TypeInfo.Of<Secret>().Fields[1].Type.Size) != 8) return 3;
        if (Comptime(() => TypeInfo.Of<Secret>().Fields[1].Offset) != 8) return 4;
        return new Secret(5, 6).Code() == 5 ? 0 : 5;
    }
}
