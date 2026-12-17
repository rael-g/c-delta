static class Program
{
    static int Main()
    {
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                if (i == 1 && j == 1) goto done;
            }
        }

        return 1;
    done:
        return 0;
    }
}
