static class Program
{
    static void Fill(out int value) => value = 4;
    static void Bump(ref int value) => value++;
    static int Read(in int value) => value;
    static int ReadOnly(ref readonly int value) => value;
    static int Scoped(scoped ref int value) => value;

    static int Main()
    {
        Fill(out int a);
        Bump(ref a);
        int b = 5;
        if (Read(in b) != 5 || ReadOnly(in b) != 5 || Scoped(ref b) != 5) return 1;
        return a == 5 ? 0 : 2;
    }
}
