static class Crc
{
    public static readonly uint[] Table = MakeTable();

    static uint[] MakeTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[(int)i] = c;
        }
        return table;
    }
}

static class Program
{
    static int Main()
    {
        return Crc.Table[8] == 0x0EDB8832u && Crc.Table[255] == 0x2D02EF8Du && Crc.Table.Length == 256 ? 42 : 1;
    }
}
