interface IBox<T>
{
    T Get();
}

interface IBoxSet<T> : IBox<T>
{
    void Set(T value);
}

struct Cell<T> : IBoxSet<T>
{
    public T Value;

    public T Get() => Value;

    public void Set(T value) => Value = value;
}

static class P
{
    static int Main()
    {
        var cell = new Cell<int> { Value = 5 };
        IBox<int> box = Interface<IBox<int>>.Of(ref cell);
        if (box.Get() != 5) return 1;
        IBoxSet<int> settable = Interface<IBoxSet<int>>.Of(ref cell);
        settable.Set(6);
        IBox<int> up = settable;
        return up.Get() == 6 ? 0 : 2;
    }
}
