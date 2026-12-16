interface IGet<T>
{
    T Get();
}

struct Box<T> : IGet<T>
{
    public T Item;

    public T Get() => Item;
}

static class Program
{
    static IGet<T> Wrap<T>(ref Box<T> box) => Interface<IGet<T>>.Of(ref box);

    static int Main()
    {
        Box<int> box = default;
        box.Item = 7;
        IGet<int> value = Wrap(ref box);
        Box<long> wide = default;
        wide.Item = 9;
        IGet<long> other = Wrap(ref wide);
        return value.Get() == 7 && other.Get() == 9 ? 0 : 1;
    }
}
