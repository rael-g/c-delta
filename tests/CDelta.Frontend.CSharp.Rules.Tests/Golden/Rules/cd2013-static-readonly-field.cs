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
    public static readonly Bag Shared;

    public static void Run()
    {
        Shared.Add(1);
    }
}
