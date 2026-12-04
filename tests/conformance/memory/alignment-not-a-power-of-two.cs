using CDelta;
using Std;

static class Program
{
    static int Main()
    {
        var pages = new PageAllocator();
        return pages.Alloc(8, 3).IsError ? 1 : 0;
    }
}
