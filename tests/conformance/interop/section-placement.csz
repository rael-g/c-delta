static unsafe class Program
{
#if OS_MACOS
    const string TableSection = "__DATA,cd_table";
    const string TextSection = "__TEXT,cd_text";
#else
    const string TableSection = ".cd.table";
    const string TextSection = ".cd.text";
#endif

    [Section(TableSection)]
    public static readonly int Limit = 7;

    [Section(TextSection)]
    static int Twice(int value) => value * 2;

    static int Main() => Twice(Limit) == 14 ? 0 : 1;
}
