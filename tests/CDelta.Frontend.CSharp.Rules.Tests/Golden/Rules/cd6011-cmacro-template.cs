static unsafe class C
{
    [CMacro("offsetof({T}, {0})")] public static extern nuint offsetof<T>(int field);

    [CMacro("sizeof({U})")] public static extern nuint wrongType<T>();

    [CMacro("({0} + {1})")] public static extern int wrongArgument(int a);

    [CMacro("{0}")] public static extern int fine(int a);
}
