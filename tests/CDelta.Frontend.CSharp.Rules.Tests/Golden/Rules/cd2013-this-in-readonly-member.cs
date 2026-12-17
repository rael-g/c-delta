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

    public readonly void Add(int score)
    {
        Names.Add(score);
    }
}
