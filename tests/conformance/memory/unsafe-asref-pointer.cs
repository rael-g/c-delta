using System.Runtime.CompilerServices;

struct Pair
{
    public int A;
    public long B;
}

static unsafe class Program
{
    static int Main()
    {
        Pair value = new Pair { A = 1, B = 2 };
        void* address = &value;
        ref Pair view = ref Unsafe.AsRef<Pair>(address);
        if (view.A != 1 || view.B != 2) return 1;
        view.A = 40;
        Unsafe.AsRef<Pair>(address).B += 2;
        return value.A == 40 && value.B == 4 ? 0 : 2;
    }
}
