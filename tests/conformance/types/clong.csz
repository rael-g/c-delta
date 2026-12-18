using System.Runtime.InteropServices;

static class P
{
    static CULong Twice(CULong value) => new CULong((nuint)(value.Value * 2));

    public static int Main()
    {
        CLong negative = new CLong(-5);
        CLong wide = new CLong((nint)40);
        CULong small = new CULong(7u);
        CULong doubled = Twice(small);
        return (int)(wide.Value + negative.Value) + (int)doubled.Value - 7;
    }
}
