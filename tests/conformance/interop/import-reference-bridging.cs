[Import("bridge.h", IncludeDirs = ["headers"], Only = ["bridge"])]
static unsafe partial class B { }

static unsafe class Program
{
    private const byte Letter = 7;
    private const int Count = 5;
    private const int Expected = Letter + Count;

    static void Store(out byte target) => target = Letter;

    static void Bump(ref int target) => target += Count;

    static int Read(in byte source) => source;

    static int Main()
    {
        B.bridge value = default;
        Store(out value.letter);
        Bump(ref value.count);
        byte* viaAddress = &value.letter;
        int* countAddress = &value.count;
        *countAddress += 0;
        if (*viaAddress != Letter || *countAddress != Count) return 1;
        return Read(in value.letter) + value.count == Expected ? 0 : 2;
    }
}
