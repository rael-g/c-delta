using CDelta;

struct Store
{
    public int Plain(int value) => value;

    public T Pick<T>(T first, int second) => first;

    public static void Visit<TItem, TOther>(TItem item, ref TOther other)
    {
    }
}

static class Program
{
    static bool Is(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text)
    {
        if (name.Length != text.Length) return false;
        for (int i = 0; i < text.Length; i++)
        {
            if (name[i] != text[i]) return false;
        }

        return true;
    }

    static int Describe()
    {
        var store = TypeInfo.Of<Store>();
        if (store.Methods.Length != 1 || store.GenericMethods.Length != 2) return -1;
        var pick = store.GenericMethods[0];
        if (!Is(pick.Name, "Pick"u8) || pick.IsStatic || pick.Parameters.Length != 2) return -2;
        if (pick.Parameters[1].Type != TypeInfo.Of<int>()) return -3;
        var visit = store.GenericMethods[1];
        if (!Is(visit.Name, "Visit"u8) || !visit.IsStatic || visit.Parameters[1].Passing != Passing.Ref) return -4;
        return 42;
    }

    public static readonly int Described = Describe();

    static int Main() => Described;
}
