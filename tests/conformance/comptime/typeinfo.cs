struct Pair
{
    public int First;
    public long Second;
}

static class Program
{
    static int Describe<T>()
    {
        if (TypeInfo.Of<T>().Kind == TypeKind.Int)
            return TypeInfo.Of<T>().Signed ? 1 : 2;
        if (TypeInfo.Of<T>().Kind == TypeKind.Struct)
            return TypeInfo.Of<T>().Size + TypeInfo.Of<T>().Alignment;
        return 0;
    }

    static int Main()
    {
        TypeInfo info = TypeInfo.Of<int>();
        int same = info == TypeInfo.Of<int>() ? 100 : 0;
        return Describe<int>() + Describe<uint>() * 10 + Describe<Pair>() + Describe<float>() + same;
    }
}
