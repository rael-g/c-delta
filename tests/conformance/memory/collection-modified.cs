using CDelta;
using Std;

static class Program
{
    static int Main()
    {
        var c = new CAllocator();
        var list = new List<int>(Interface<IAllocator>.Of(ref c));
        list.Add(1);
        foreach (int value in list) list.Add(value);
        return 0;
    }
}
