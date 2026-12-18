static unsafe class Program
{
    public static readonly int* Dangling = Take();

    static int* Take()
    {
        int local = 1;
        int* result = null;
        Store(&result, &local);
        return result;
    }

    static void Store(int** slot, int* value) => *slot = value;

    static int Main() => *Dangling;
}
