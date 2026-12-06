[Import("slots.h", IncludeDirs = ["headers"], Only = ["slot_"])]
static unsafe partial class S { }

static unsafe class Program
{
    static int Length(S.slot_table* self, byte* text)
    {
        int length = 0;
        while (text[length] != 0) length++;
        return length;
    }

    static int First(S.slot_table* self, byte* bytes) => bytes[0];

    static ulong Widen(ulong value) => value + 1;

    static int Main()
    {
        S.slot_table table = default;
        table.length = &Length;
        table.first = &First;
        table.widen = &Widen;
        S.slot_wide wide = new S.slot_wide { value = S.slot_widen(&table, 41) };
        byte letter = (byte)'A';
        int viaSlot = table.length(&table, "four");
        int viaHeader = "three".Bytes.Length;
        int viaC = S.slot_call_length(&table, "four") + S.slot_call_first(&table, &letter);
        return viaSlot + viaHeader + table.first(&table, &letter) + (int)wide.value + viaC;
    }
}
