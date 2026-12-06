[Import("slots.h", IncludeDirs = ["headers"], Only = ["slot_"])]
static unsafe partial class S { }

static unsafe class Program
{
    private const int Expected = 5;

    static int Length(S.slot_table* self, byte* text)
    {
        int length = 0;
        while (text[length] != 0) length++;
        return length;
    }

    static int First(S.slot_table* self, byte* bytes) => bytes[0] == 0 ? 0 : 1;

    static ulong Widen(ulong value) => value;

    public static S.slot_table Table = new S.slot_table { length = &Length, first = &First, widen = &Widen };

    static int Main()
    {
        S.slot_table table = Table;
        byte letter = (byte)'A';
        return S.slot_call_length(&table, "four") + S.slot_call_first(&table, &letter) == Expected ? 0 : 1;
    }
}
