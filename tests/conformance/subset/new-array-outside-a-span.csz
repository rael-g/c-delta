using System;

public static class P
{
    public static byte[] Field = new byte[4];

    public static void F()
    {
        byte[] x = new byte[32];
        var y = new byte[4];
        Span<byte> ok = new byte[8];
        ok[0] = x[0] + y[0] > 0 ? (byte)1 : (byte)0;
    }
}
