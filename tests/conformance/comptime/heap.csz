using System;
using CDelta;

unsafe struct Node
{
    public int Value;
    public Node* Next;
}

unsafe struct Table
{
    public Span<int> Squares;
    public Node* First;
    public byte* Bytes;
}

static unsafe class Program
{
    static Table Build()
    {
        IAllocator allocator = Builtin.ComptimeAllocator;
        var table = new Table();
        Span<byte> raw = allocator.Alloc(4 * 4, 4).Value;
        raw = allocator.Resize(raw, 8 * 4, 4).Value;
        fixed (byte* start = raw)
        {
            table.Squares = new Span<int>((int*)start, 8);
        }

        for (int i = 0; i < 6; i++) table.Squares[i] = i * i;

        Node* first = null;
        for (int i = 0; i < 3; i++)
        {
            Span<byte> memory = allocator.Alloc((nuint)sizeof(Node), 8).Value;
            fixed (byte* start = memory)
            {
                Node* node = (Node*)start;
                node->Value = i + 1;
                node->Next = first;
                first = node;
            }
        }

        table.First = first;
        Span<byte> bytes = allocator.Alloc(3, 1).Value;
        bytes[0] = 2;
        fixed (byte* start = bytes)
        {
            table.Bytes = start;
        }

        Span<byte> scratch = allocator.Alloc(16, 1).Value;
        allocator.Free(scratch);
        return table;
    }

    public static Table Built = Build();

    static int Main()
    {
        int total = 0;
        foreach (int square in Built.Squares) total += square;
        for (Node* node = Built.First; node != null; node = node->Next) total = total * 2 + node->Value;
        Built.Squares[7] = 1;
        return total + Built.Squares[7] + Built.Bytes[0] == 55 * 8 + 3 * 4 + 2 * 2 + 1 + 1 + 2 ? 42 : 1;
    }
}
