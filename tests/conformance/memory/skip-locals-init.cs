using System.Runtime.CompilerServices;

static unsafe class Program
{
    [SkipLocalsInit]
    static int Sized(int length)
    {
        byte* memory = stackalloc byte[length];
        for (int i = 0; i < length; i++)
        {
            memory[i] = (byte)i;
        }

        return memory[length - 1];
    }

    [SkipLocalsInit]
    static int Looped()
    {
        int total = 0;
        for (int round = 0; round < 3; round++)
        {
            int* memory = stackalloc int[2];
            memory[0] = round;
            total += memory[0];
        }

        return total;
    }

    [SkipLocalsInit]
    static int Fixed()
    {
        int* memory = stackalloc int[4];
        memory[3] = 9;
        return memory[3];
    }

    static int Zeroed(int length)
    {
        byte* memory = stackalloc byte[length];
        return memory[length - 1];
    }

    static int Main()
    {
        if (Sized(8) != 7)
        {
            return 1;
        }

        if (Looped() != 3)
        {
            return 2;
        }

        if (Fixed() != 9)
        {
            return 4;
        }

        return Zeroed(16) == 0 ? 0 : 3;
    }
}
