static class Program
{
    public struct Rejected
    {
        public int Value;
    }

    [CompileErrorAtCaller]
    static void Reject<T>()
    {
        CompileError("type rejected", TypeInfo.Of<T>().Location);
    }

    static int Main()
    {
        Reject<Rejected>();
        Reject<Rejected>();
        return new Rejected { Value = 0 }.Value;
    }
}
