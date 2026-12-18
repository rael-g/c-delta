using Bags;
using CDelta;
using Std;

struct Mine : IBag
{
    public int Sums;

    public int Sum(ReadOnlySpan<int> items)
    {
        Sums++;
        int total = 0;
        foreach (int item in items)
        {
            total += item;
        }

        return total;
    }

    public int Mode(int level) => level + 1;

    public int Label(CString text, CString? extra) => text.AsSpan()[0] + extra.Value.AsSpan()[0];
}

struct Quiet : IBag
{
    public int Sum(ReadOnlySpan<int> items) => items.Length;

    public int Mode(int level) => level;
}

static class Program
{
    private const int MineDriven = 6 + 5 * 10 + (81 + 65) * 1000;
    private const int QuietDriven = 3 + 4 * 10;
    private const int NativeDriven = 6 + 40 * 10;

    static int Main()
    {
        Mine mine = default;
        Quiet quiet = default;
        IBag native = Api.BagNative();
        bool ok = Api.BagDrive(Interface<IBag>.Of(ref mine)) == MineDriven && mine.Sums == 1
            && Api.BagDrive(Interface<IBag>.Of(ref quiet)) == QuietDriven
            && Api.BagDrive(native) == NativeDriven && native.Mode(2) == 20;
        return ok ? 0 : 1;
    }
}
