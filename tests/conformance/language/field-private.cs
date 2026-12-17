static class Program
{
    struct Counter
    {
        int _count;
        private long _total;

        public Counter(int start)
        {
            _count = start;
            _total = 0;
        }

        public int Add(int by)
        {
            _count += by;
            _total += _count;
            return _count;
        }

        public long Total() => _total;

        public struct Probe
        {
            public static int Read(Counter counter) => counter._count;
        }
    }

    static int Main()
    {
        var counter = new Counter(10);
        counter.Add(5);
        counter.Add(7);
        if (Counter.Probe.Read(counter) != 22) return 1;
        return counter.Total() == 37 ? 0 : 2;
    }
}
