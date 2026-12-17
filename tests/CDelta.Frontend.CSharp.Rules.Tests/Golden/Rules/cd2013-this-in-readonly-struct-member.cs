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

    public void Run(in Bag other)
    {
        other.Add(1);
    }

    public static void Local(ref readonly Bag other)
    {
        other.Add(1);
        ref readonly Bag alias = ref other;
        alias.Add(2);
    }
}
