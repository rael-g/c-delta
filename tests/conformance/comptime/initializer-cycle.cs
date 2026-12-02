static class Program
{
    public static int First = Second + 1;
    public static int Second = First + 1;

    static int Main()
    {
        return First;
    }
}
