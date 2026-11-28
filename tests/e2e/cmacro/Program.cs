[Import("macros.h", Only = ["counter", "NULL_INT"])]
static unsafe partial class M
{
    [CMacro] public static extern int ADD(int a, int b);

    [CMacro] public static extern T MAX<T>(T a, T b);

    [CMacro] public static extern void SWAP_INTS(ref int a, ref int b);

    [CMacro] public static extern int BUMP(ref int p);

    [CMacro("sizeof({T})")] public static extern nuint SIZE_OF<T>();

    [CMacro("(({0}) * 2)")] public static extern int DOUBLE_OF(int x);

    [CMacro("COUNTER_ADDRESS")] public static readonly int* CounterAddress;
}

static unsafe class Program
{
    static int Main()
    {
        int left = 1;
        int right = 2;
        M.SWAP_INTS(ref left, ref right);
        int bumped = 10;
        int before = M.BUMP(ref bumped);
        int total = M.ADD(left, right) + M.MAX(3, 9) + (int)M.MAX(2L, 1L) + before + bumped;
        total += (int)M.SIZE_OF<long>() + M.DOUBLE_OF(4);
        if (M.NULL_INT != null)
        {
            return 1;
        }

        *M.CounterAddress += 1;
        return total + M.counter;
    }
}
