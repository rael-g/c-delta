struct Bag
{
    public int Count;

    public void Add(int item)
    {
        Count += item;
    }

    public readonly int Peek() => Count;

    public int this[int index] => Count;
}

struct Holder
{
    public Bag Names;
    public readonly Bag Locked;

    public Holder(int seed)
    {
        Locked = default;
        Locked.Add(seed);
    }

    public void Run()
    {
        Names.Add(1);
        _ = Locked.Peek();
        var plain = new Bag();
        plain.Add(1);
        using var scoped = new Disposable();
        scoped.Mutate();
    }

    public readonly int Read() => Names.Peek();
}

struct Disposable : IDisposable
{
    public int Value;

    public void Mutate()
    {
        Value++;
    }

    public void Dispose()
    {
    }
}

readonly struct Frozen
{
    public readonly int Value;

    public int Get() => Value;
}

struct FrozenHolder
{
    public readonly Frozen Item;

    public readonly int Run() => Item.Get();
}

readonly struct Wrapper
{
    public readonly Bag Inner;

    public int Total() => Inner.Peek();
}
