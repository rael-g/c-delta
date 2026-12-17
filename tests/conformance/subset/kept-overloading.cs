static class Program
{
    static int Pick(int x) => 1;
    static int Pick(long x) => 2;
    static int Pick(int x, int y) => 3;

    static int Main() => Pick(1) == 1 && Pick(1L) == 2 && Pick(1, 2) == 3 ? 0 : 1;
}
