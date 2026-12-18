struct Frame
{
    public int Tag;
    public byte[] Data = new byte[8];
}

static unsafe class Program
{
    public static extern Frame* Open(Frame* previous);

    public static Frame* Self(Frame* frame) => frame;
}
