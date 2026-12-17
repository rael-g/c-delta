unsafe struct Held
{
    public byte[] Data = new byte[4];

    public int Fill()
    {
        fixed (byte* data = Data)
        {
            data[3] = 7;
        }

        return Data[3];
    }
}

static class P
{
    static int Main()
    {
        Held held = default;
        return held.Fill() - 7;
    }
}
