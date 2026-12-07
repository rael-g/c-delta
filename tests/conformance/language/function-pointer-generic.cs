static unsafe class Program
{
    const int Marker = 7;

    static int Weigh<T>(int count) where T : unmanaged => count * sizeof(T);

    static int Apply<T>(int count) where T : unmanaged
    {
        delegate*<int, int> weigh = &Weigh<T>;
        return weigh(count);
    }

    static int Main()
    {
        delegate*<int, int> direct = &Weigh<long>;
        return direct(Marker) == 56 && Apply<int>(Marker) == 28 && Apply<byte>(Marker) == Marker ? 0 : 1;
    }
}
