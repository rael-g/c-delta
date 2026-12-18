struct Header
{
    public int Id;
    public byte[] Name = new byte[6];
}

struct Packet
{
    public Header Head;
    public ushort[] Words = [1, 2, 3];
}

static unsafe class Program
{
    static int Take(Packet* packet) => packet->Head.Id + packet->Words[2] + packet->Head.Name[1];

    static int Main()
    {
        Packet packet = new();
        packet.Head.Id = 30;
        packet.Head.Name[1] = 2;
        Header* head = &packet.Head;
        head->Id += 1;
        return Take(&packet) + sizeof(Packet) == 36 + 20 ? 42 : 1;
    }
}
