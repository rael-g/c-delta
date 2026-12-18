enum Color { Red, Green }

static class Program
{
    static int Pick(Color color)
    {
        int r = 0;
        switch (color)
        {
            case Color.Red:
                r = 1;
                break;
            case Color.Green:
                r = 2;
                break;
        }

        return r;
    }

    static int Main()
    {
        int count = 0;
        for (int i = 0; i < 5; i++)
        {
            if (i == 1) continue;
            if (i == 4) break;
            count++;
        }

        return Pick(Color.Green) == 2 && count == 3 ? 0 : 1;
    }
}
