struct Scaler(int factor)
{
    public int Apply(int value) => value * factor;

    public int Twice(int value) => Apply(value) + Apply(value);
}

static class Program
{
    static int Main()
    {
        var scaler = new Scaler(3);
        return scaler.Apply(4) + scaler.Twice(5);
    }
}
