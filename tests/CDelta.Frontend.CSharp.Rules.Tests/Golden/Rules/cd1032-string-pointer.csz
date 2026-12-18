static unsafe class M
{
    public const string Constant = "ok";

    static void F(string runtime)
    {
        byte* fine = "literal";
        byte* alsoFine = Constant;
        byte* bad = runtime;
    }
}

namespace Std
{
    public unsafe struct CString
    {
        public byte* Pointer;

        public static implicit operator CString(string constant) => default;
    }
}

static class C
{
    static void G(string runtime)
    {
        Std.CString fine = "literal";
        Std.CString bad = runtime;
    }
}
