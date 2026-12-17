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

    public static ref readonly Bag View(ref readonly Bag bag) => ref bag;

    public void Run()
    {
        View(in Names).Add(1);
    }
}
