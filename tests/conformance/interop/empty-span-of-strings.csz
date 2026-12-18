static class Program
{
    static int Count(ReadOnlySpan<string> values) => values.Length;

    static int Main()
    {
        ReadOnlySpan<string> none = [];
        return Count(none) + Count(["a", "b"]);
    }
}
