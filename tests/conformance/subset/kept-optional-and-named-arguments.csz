static class Program
{
    static int Scale(int value, int factor = 2, int offset = 0) => value * factor + offset;

    static int Main()
    {
        if (Scale(3) != 6) return 1;
        if (Scale(3, 4) != 12) return 2;
        if (Scale(3, offset: 1) != 7) return 3;
        if (Scale(offset: 1, value: 3, factor: 3) != 10) return 4;
        return 0;
    }
}
