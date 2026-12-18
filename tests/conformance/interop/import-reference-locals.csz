[Import("bridge.h", IncludeDirs = ["headers"], Only = ["bridge"])]
static unsafe partial class B { }

static unsafe class Program
{
    private const byte Letter = 9;
    private const int Count = 6;

    static ref byte LetterOf(ref B.bridge value) => ref value.letter;

    static int Main()
    {
        B.bridge value = default;
        ref byte letter = ref value.letter;
        letter = Letter;
        ref int count = ref value.count;
        count = Count;
        ref byte returned = ref LetterOf(ref value);
        returned++;
        if (B.bridge_sum(&value) != Letter + 1 + Count) return 1;
        return value.letter == Letter + 1 ? 0 : 2;
    }
}
