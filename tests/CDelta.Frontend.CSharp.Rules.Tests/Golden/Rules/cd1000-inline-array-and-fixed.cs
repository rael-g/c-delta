using System.Runtime.CompilerServices;

[InlineArray(4)]
struct Four
{
    public int Element;
}

unsafe struct Packet
{
    public fixed byte Name[8];
}
