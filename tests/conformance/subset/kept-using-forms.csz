global using Twice = Lib.Doubler;
using static Lib.Doubler;
using Alias = Lib.Doubler;

namespace Lib
{
    static class Doubler
    {
        public static int Apply(int x) => x * 2;
    }
}

static class Program
{
    static int Main()
    {
        if (Apply(2) != 4) return 1;
        if (Alias.Apply(3) != 6) return 2;
        if (Twice.Apply(4) != 8) return 3;
        return 0;
    }
}
