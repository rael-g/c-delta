class Node
{
}

struct Holder
{
    public int Tag;
    public Node Next;
    public byte[] Data = new byte[2];
}

static unsafe class Program
{
    static int Take(Holder* holder) => holder->Tag;
}
