static class Program
{
    [Section(".data.table"), ThreadStatic]
    public static int Table;

    static int Main() => Table;
}
