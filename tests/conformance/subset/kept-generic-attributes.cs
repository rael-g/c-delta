class MarkAttribute<T> : Attribute
{
}

[Mark<int>]
struct Marked
{
    public int X;
}

static class Program
{
    static int Main() => new Marked().X;
}
