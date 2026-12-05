static class Program
{
    static int Name(int value) => value switch
    {
        0 => 1,
        1 => 2,
    };

    static int Main() => Name(0);
}
