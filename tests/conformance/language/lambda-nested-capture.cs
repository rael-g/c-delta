using System;

static class Program
{
    static int Main()
    {
        int total = 40;
        Func<int> middle = () =>
        {
            Func<int> inner = () => ++total;
            return inner();
        };

        int Outer()
        {
            int Inner() => total + 1;
            return Inner();
        }

        int first = middle();
        return first == 41 && total == 41 && Outer() == 42 ? 0 : 1;
    }
}
