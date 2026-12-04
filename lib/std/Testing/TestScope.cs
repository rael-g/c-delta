namespace Std;

internal static unsafe class TestScope
{
    private const int StandardError = 2;
    private const int DigitCapacity = 20;
    private const int Radix = 10;

    public static CAllocator _backing;
    public static DebugAllocator _allocator;
    public static bool _active;

    public static void Begin()
    {
        _backing = new CAllocator();
        _allocator = new DebugAllocator(Interface<IAllocator>.Of(ref _backing));
        _active = true;
    }

    public static nuint End()
    {
        nuint blocks = (nuint)_allocator.LiveCount();
        _allocator.Dispose();
        _active = false;
        return blocks;
    }

    public static void ReportLeak(nuint blocks)
    {
        Debug.Print("leak: "u8);
        byte* digits = stackalloc byte[DigitCapacity];
        int start = DigitCapacity;
        nuint rest = blocks;
        do
        {
            start--;
            digits[start] = (byte)('0' + (int)(rest % Radix));
            rest /= Radix;
        }
        while (rest != 0);

        Debug.Print(new ReadOnlySpan<byte>(digits + start, DigitCapacity - start));
        Debug.Print(" blocks\n"u8);
    }
}
