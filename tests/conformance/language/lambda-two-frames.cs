using System;

static class Program
{
    static int Main()
    {
        int outer = 1;
        Func<int> first = () =>
        {
            int middle = 10;
            Func<int> second = () =>
            {
                int inner = 100;
                Func<int> third = () => outer++ + middle++ + inner++;
                return third() + inner;
            };

            return second() + middle;
        };

        int Top(int seed)
        {
            int Deep() => seed + outer;
            return Deep();
        }

        int result = first();
        return result == 223 && outer == 2 && Top(5) == 7 ? 0 : 1;
    }
}
