static class Tables
{
    public static readonly byte[] Squares = MakeSquares();
    public static readonly int[] Tail = Slice();
    public static readonly long[] Pair = Both();
    public static readonly int[] Direct = [1, 2, 3];

    const int Count = 6;

    static byte[] MakeSquares()
    {
        byte[] squares = new byte[Count];
        for (int i = 0; i < squares.Length; i++)
        {
            squares[i] = (byte)(i * i);
        }

        return squares;
    }

    static int[] Slice() => Fill(4);

    static int[] Fill(int start)
    {
        int[] filled = [0, 0, 0];
        for (int i = 0; i < filled.Length; i++)
        {
            filled[i] = start + i;
        }

        return filled;
    }

    static long[] Both()
    {
        long[] pair = new long[2];
        pair[0] = Squares[5];
        pair[1] = Tail[2];
        return pair;
    }
}

static class Program
{
    static int Main()
    {
        Span<byte> squares = Tables.Squares;
        return squares.Length == 6 && squares[5] == 25 && Tables.Tail.Length == 3 && Tables.Tail[2] == 6
            && Tables.Pair[0] == 25 && Tables.Pair[1] == 6 && Tables.Direct.Length == 3 && Tables.Direct[1] == 2 ? 42 : 1;
    }
}
