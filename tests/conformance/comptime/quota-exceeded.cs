static class Program
{
    static int Spin()
    {
        int i = 0;
        while (i < 1500000)
            i++;
        return i;
    }

    public static int Value = Spin();

    static int Main() => Value - 1500000;
}
