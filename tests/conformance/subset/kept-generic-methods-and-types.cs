struct Box<T>
{
    public T Value;
}

static class Program
{
    static T Identity<T>(T value) => value;

    static int Main()
    {
        var b = new Box<int> { Value = Identity(5) };
        return b.Value == 5 ? 0 : 1;
    }
}
