using System.Collections.Generic;

static class Program
{
    [StructLayout(LayoutKind.Explicit)]
    struct Overlay
    {
        [FieldOffset(0)]
        public int Whole;

        [FieldOffset(0)]
        public short Low;
    }

    static bool Same<T>(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);

    static int Main() => Same(new Overlay(), new Overlay()) ? 0 : 1;
}
