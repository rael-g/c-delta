struct S
{
    public int A = 5;
    public int B;
    public S(int b) { B = b; }
}
static class Program
{
    static int Main()
    {
        var s = new S(37);
        return s.A + s.B;
    }
}
