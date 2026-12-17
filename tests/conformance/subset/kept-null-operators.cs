static class Program
{
    static int Main()
    {
        int? a = null;
        a ??= 4;
        int? b = 5;
        int? c = a + b;
        return a == 4 && c == 9 ? 0 : 1;
    }
}
