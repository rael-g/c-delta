using Std;

static unsafe class Program
{
    static int Main()
    {
        string runtime = "text";
        CString text = runtime;
        return text.AsSpan().Length;
    }
}
