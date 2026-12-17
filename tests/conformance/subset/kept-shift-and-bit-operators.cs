static class Program
{
    static int Main()
    {
        int a = -16;
        int six = 6;
        if ((a >> 2) != -4) return 1;
        if ((a >>> 28) != 15) return 2;
        if ((six & 3) != 2 || (six | 1) != 7 || (six ^ 3) != 5 || ~six != -7) return 3;
        return 0;
    }
}
