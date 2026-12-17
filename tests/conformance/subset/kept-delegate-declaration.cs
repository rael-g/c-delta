delegate int Binary(int a, int b);

static class Program
{
    static int Add(int a, int b) => a + b;

    static int Main()
    {
        Binary op = Add;
        return op(20, 22) == 42 ? 0 : 1;
    }
}
