using Std;

static unsafe class Program
{
    static int Main()
    {
        int* storage = stackalloc int[4];
        var numbers = new Span<int>(storage, 4);
        Mem.Set(numbers, 5);
        int* pair = stackalloc int[2];
        pair[0] = 1;
        pair[1] = 2;
        Mem.Copy(new ReadOnlySpan<int>(pair, 2), numbers);
        int first = 10;
        int second = 20;
        Mem.Swap(ref first, ref second);
        return numbers[0] + numbers[1] + numbers[2] + numbers[3] + first - second;
    }
}
