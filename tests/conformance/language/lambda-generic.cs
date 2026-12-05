using System;

static class Program
{
    public struct Holder<T>
    {
        public static int Count(T value)
        {
            int seen = 1;
            Func<int> next = () => ++seen;
            return next();
        }
    }

    static T Echo<T>(T value)
    {
        T kept = value;
        Func<T> read = () => kept;
        Func<T, T> same = static item => item;

        T Twice()
        {
            Func<T> deeper = () => same(read());
            return deeper();
        }

        U Pick<U>(U other)
        {
            T ignored = kept;
            return other;
        }

        Func<int> number = () => Pick(7);
        return number() == 7 && Pick<long>(3L) == 3L ? Twice() : default;
    }

    static int Main() => Echo(40) + (int)Echo(1L) + Holder<byte>.Count(0) == 43 ? 0 : 1;
}
