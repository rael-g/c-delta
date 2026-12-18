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
    public readonly Bag Items;

    public void Run()
    {
        Items.Add(1);
        _ = Items[0];
    }
}
