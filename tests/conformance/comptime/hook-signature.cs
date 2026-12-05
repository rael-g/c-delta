static class Program
{
    [CompilationHook]
    static void Check(Compilation compilation) { }

    static int Main() => 0;
}
