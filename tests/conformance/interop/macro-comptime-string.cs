using CDelta;

[Import("layout.h", IncludeDirs = ["headers"], Only = ["record"])]
static unsafe partial class L
{
    [CMacro] public static extern nuint FIELD_SIZE([Comptime] string name);

    [CMacro] public static extern long ADD_FIELD(L.record value, [Comptime] string name);

    [CMacro("offsetof(struct record, {0}) + {1}")] public static extern nuint OffsetOf([Comptime] string field, nuint extra);
}

static class Program
{
    static int Main()
    {
        var record = new L.record { id = 3, total = 30 };
        nuint sizes = L.FIELD_SIZE("id") + L.FIELD_SIZE("total");
        long added = L.ADD_FIELD(record, "total");
        nuint offset = L.OffsetOf("total", 2);
        return sizes == 12 && added == 31 && offset == 10 ? 42 : 1;
    }
}
