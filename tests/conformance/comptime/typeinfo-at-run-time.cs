static class Program
{
    static int Take(TypeInfo info) => 0;

    static int Main() => Take(TypeInfo.Of<int>());
}
