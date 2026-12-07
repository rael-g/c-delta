using CDelta;

struct Plain
{
    public int Value;
}

static class Program
{
    public static readonly int Bad = Read();

    static int Read() => TypeInfo.Of<Plain>().Invoke().Parameters.Length;

    static int Main() => Bad;
}
