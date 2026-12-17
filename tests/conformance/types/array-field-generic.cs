struct Buffer<T> where T : unmanaged
{
    public T[] Items = new T[3];
    public int Count;

    public Buffer()
    {
    }

    public void Push(T item)
    {
        Items[Count] = item;
        Count++;
    }

    public readonly T Get(int at) => Items[at];
}

static class Program
{
    static int Main()
    {
        Buffer<int> ints = new();
        ints.Push(10);
        ints.Push(20);
        Buffer<long> longs = new();
        longs.Push(3);
        return (int)(ints.Get(0) + ints.Get(1) + longs.Get(0) + longs.Items.Length) == 36 ? 42 : 1;
    }
}
