static class Program
{
    [Weak]
    static int Value() => 1;

    static int Main() => Value() - 1;
}
