struct Marker()
{
    public int Value;
}

struct Pair(int first, int second)
{
    public int Sum = first + second;
}

static class Program
{
    static int Main()
    {
        var marker = new Marker();
        marker.Value = 40;
        var pair = new Pair(1, 1);
        return marker.Value + pair.Sum;
    }
}
