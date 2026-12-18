static unsafe class Program
{
    struct Counter
    {
        public int Value;

        public void Bump()
        {
            fixed (int* value = &Value) *value += 5;
        }
    }

    static int Main()
    {
        var counter = new Counter { Value = 2 };
        counter.Bump();
        return counter.Value;
    }
}
