using CDelta;

interface IBase
{
    int Inherited();
}

interface IWorker : IBase
{
    void Start(int count, ref int total);

    int Peek(in int value, out int other);

    int Twice(int value) => value * 2;
}

interface IBox<T>
{
    T Get(T fallback);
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
        var methods = TypeInfo.Of<IWorker>().Methods;
        int total = methods.Length * 1000;
        if (!Is(methods[0].Name, "Start"u8) || !Is(methods[1].Name, "Peek"u8) || !Is(methods[2].Name, "Twice"u8))
            return -1;
        if (!Is(methods[0].Parameters[0].Name, "count"u8) || !Is(methods[0].Parameters[1].Name, "total"u8))
            return -2;
        if (methods[0].Parameters[1].Passing != Passing.Ref || methods[1].Parameters[0].Passing != Passing.In || methods[1].Parameters[1].Passing != Passing.Out || methods[0].Parameters[0].Passing != Passing.Value)
            return -3;
        if (methods[0].IsStatic || methods[2].Parameters.Length != 1)
            return -4;
        if (methods[1].ReturnType != TypeInfo.Of<int>() || methods[0].ReturnType.Kind != TypeKind.Void)
            return -5;
        var generic = TypeInfo.Of<IBox<long>>().Methods;
        if (generic.Length != 1 || generic[0].ReturnType != TypeInfo.Of<long>() || generic[0].Parameters[0].Type != TypeInfo.Of<long>())
            return -6;
        return total + TypeInfo.Of<IBase>().Methods.Length;
    }

    public static readonly int Described = Describe();

    static int Main() => Described == 3001 ? 42 : 1;
}
