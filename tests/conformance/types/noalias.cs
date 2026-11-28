static unsafe class P
{
    static int Combine([NoAlias] int* left, [NoAlias] int* right, int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            total += left[i] * right[i];
        }

        return total;
    }

    public static int Main()
    {
        int* left = stackalloc int[3] { 1, 2, 3 };
        int* right = stackalloc int[3] { 4, 5, 6 };
        return Combine(left, right, 3) + 10;
    }
}
