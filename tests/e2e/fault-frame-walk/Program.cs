[Import("stray.h")]
static unsafe partial class N { }

static unsafe class Program
{
    static int Main()
    {
        N.stray_frame_fault(null);
        return 0;
    }
}
