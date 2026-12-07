using CDelta;

interface IFirst
{
    int One();
}

interface ISecond<T>
{
    T Two();
}

interface IBoth<T> : ISecond<T>, IFirst
{
}

struct Impl : IFirst, ISecond<long>
{
    public int One() => 1;

    public long Two() => 2;
}

struct Wrapper<T> : ISecond<T>
{
    public T Value;

    public T Two() => Value;
}

struct Nothing
{
}

static class Program
{
    static int Describe()
    {
        var impl = TypeInfo.Of<Impl>().Interfaces;
        if (impl.Length != 2 || impl[0].Name.Length != 6 || impl[1].Name.Length != 7) return -1;
        if (impl[1] != TypeInfo.Of<ISecond<long>>() || impl[0] != TypeInfo.Of<IFirst>()) return -2;
        var both = TypeInfo.Of<IBoth<int>>().Interfaces;
        if (both.Length != 2 || both[0] != TypeInfo.Of<ISecond<int>>() || both[0].Kind != TypeKind.Interface) return -3;
        if (both[1].Methods.Length != 1) return -4;
        var wrapper = TypeInfo.Of<Wrapper<short>>().Interfaces;
        if (wrapper.Length != 1 || wrapper[0] != TypeInfo.Of<ISecond<short>>()) return -5;
        if (TypeInfo.Of<Nothing>().Interfaces.Length != 0 || TypeInfo.Of<IFirst>().Interfaces.Length != 0) return -6;
        if (impl[1].TypeArguments.Length != 1 || impl[1].TypeArguments[0] != TypeInfo.Of<long>()) return -7;
        if (both[0].TypeArguments[0] != TypeInfo.Of<int>() || impl[0].TypeArguments.Length != 0) return -8;
        return 42;
    }

    public static readonly int Described = Describe();

    static int Main() => Described;
}
