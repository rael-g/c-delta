using Std;

static unsafe class Program
{
    private const string Name = "cdelta";

    static int Take(CString text)
    {
        return text.AsSpan().Length;
    }

    static int Main()
    {
        CString literal = "hello";
        int total = literal.AsSpan().Length + Take(Name) + Take("ab");
        Debug.Assert(total == 13);
        return total;
    }
}
