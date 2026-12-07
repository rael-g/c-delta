using CDelta;

delegate int Plain(int left, long right);

delegate void Mutate(ref int value, in long other);

unsafe struct Table
{
    public delegate*<byte*, int, long> Entry;
}

static unsafe class Program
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
        var plain = TypeInfo.Of<Plain>().Invoke();
        if (!Is(plain.Name, "Invoke"u8) || plain.IsStatic || plain.ReturnType != TypeInfo.Of<int>()) return -1;
        if (plain.Parameters.Length != 2 || plain.Parameters[1].Type != TypeInfo.Of<long>()) return -2;
        if (!Is(plain.Parameters[0].Name, "arg0"u8) || !Is(plain.Parameters[1].Name, "arg1"u8)) return -3;
        var mutate = TypeInfo.Of<Mutate>().Invoke();
        if (mutate.ReturnType.Kind != TypeKind.Void || mutate.Parameters[0].Passing != Passing.Ref || mutate.Parameters[1].Passing != Passing.In) return -4;
        if (mutate.Parameters[0].Type != TypeInfo.Of<int>()) return -5;
        var pointer = TypeInfo.Of<Table>().Fields[0].Type.Invoke();
        if (pointer.ReturnType != TypeInfo.Of<long>() || pointer.Parameters.Length != 2 || pointer.Parameters[0].Type.Kind != TypeKind.Pointer) return -6;
        if (!Is(pointer.Name, "Invoke"u8) || pointer.IsStatic) return -7;
        return 42;
    }

    public static readonly int Described = Describe();

    static int Main() => Described;
}
