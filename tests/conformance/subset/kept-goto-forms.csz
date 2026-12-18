static class Program
{
    static int Main()
    {
        int total = 0;
        int i = 0;
    again:
        i++;
        total += i;
        if (i < 3) goto again;
        switch (i)
        {
            case 3:
                total += 10;
                goto case 4;
            case 4:
                total += 100;
                goto default;
            default:
                total += 1000;
                break;
        }

        return total == 1116 ? 0 : 1;
    }
}
