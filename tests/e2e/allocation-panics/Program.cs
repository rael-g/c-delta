using CDelta;

static class Program
{
    static int Main()
    {
        int total = Grow(2);
        return Grow(total);
    }

    [AllocationPanic]
    static int Grow(int count) => Inner(count);

    [AllocationPanic]
    static int Inner(int count) => count + 1;
}
