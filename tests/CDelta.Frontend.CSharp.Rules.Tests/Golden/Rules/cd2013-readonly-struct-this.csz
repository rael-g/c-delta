struct Bag
{
    public int Count;

    public void Add(int item)
    {
        Count += item;
    }
}

readonly struct Sealed
{
    public readonly Bag Inner;

    public void Run()
    {
        Inner.Add(1);
    }
}
