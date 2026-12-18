using CDelta;

static class Program
{
    [Safety(true)]
    static int Added(int a, int b) => a + b;

    static int Main()
    {
        return Added(int.MaxValue, 1);
    }
}
