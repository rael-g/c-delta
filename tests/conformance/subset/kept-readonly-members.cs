struct Counter
{
    public int Value;

    public readonly int Peek() => Value;

    public void Bump()
    {
        Value++;
    }
}

static class Program
{
    static int Read(in Counter c) => c.Peek();

    static int Main()
    {
        var c = new Counter();
        c.Bump();
        return Read(in c) == 1 ? 0 : 1;
    }
}
