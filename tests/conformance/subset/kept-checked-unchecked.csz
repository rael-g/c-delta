static class Program
{
    static int Main()
    {
        int big = int.MaxValue;
        int wrapped = unchecked(big + 1);
        if (wrapped != int.MinValue) return 1;
        unchecked
        {
            big++;
        }

        checked
        {
            int small = 1;
            small++;
            if (small != 2) return 2;
        }

        return big == int.MinValue ? 0 : 3;
    }
}
