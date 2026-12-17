static class Program
{
    static int Main()
    {
        int i = 0;
        do
        {
            i++;
        }
        while (i < 3);
        return i == 3 ? 0 : 1;
    }
}
