using System.Runtime.CompilerServices;

[InlineArray(256)] struct Table256 { public uint _e; }

static class Crc
{
    public static readonly Table256 Table = MakeTable();

    static Table256 MakeTable()
    {
        var table = new Table256();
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
        Table256 table = Crc.Table;
        return table[8] == 0x0EDB8832u && table[255] == 0x2D02EF8Du ? 42 : 1;
    }
}
