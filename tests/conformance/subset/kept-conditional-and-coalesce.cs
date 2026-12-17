static class Program
{
    static int Main()
    {
        int? a = null;
        int b = a ?? 3;
        int c = b > 2 ? 10 : 20;
        string text = "x";
        bool same = text is "x";
        return b == 3 && c == 10 && same ? 0 : 1;
    }
}
