[Import("slots.h", IncludeDirs = ["headers"], Only = ["slot_"])]
static unsafe partial class S { }

static unsafe class Program
{
    private const int Text = 4;
    private const int Expected = Text + 1;

    static int Length(S.slot_table* self, byte* text)
    {
        int length = 0;
        while (text[length] != 0) length++;
        return length;
    }

    static int First(S.slot_table* self, byte* bytes) => bytes[0] == 0 ? 0 : 1;

    static ulong Widen(ulong value) => value;

    static int Main()
    {
        S.slot_table table = default;
        table.length = (delegate*<S.slot_table*, byte*, int>)&Length;
        table.first = (delegate*<S.slot_table*, byte*, int>)&First;
        table.widen = (delegate*<ulong, ulong>)&Widen;
        byte letter = (byte)'A';
        return S.slot_call_length(&table, "four") + S.slot_call_first(&table, &letter) == Expected ? 0 : 1;
    }
}
