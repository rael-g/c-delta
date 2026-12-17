using CDelta;

static unsafe class Program
{
    struct AllPublic
    {
        public byte A;
        public long B;
        public short C;
    }

    struct Mixed
    {
        byte _a;
        internal long _b;
        public short C;

        public Mixed(byte a, long b, short c)
        {
            _a = a;
            _b = b;
            C = c;
        }

        public byte A() => _a;
    }

    struct AllPrivate
    {
        private byte _a;
        private long _b;
        private short _c;

        public AllPrivate(byte a, long b, short c)
        {
            _a = a;
            _b = b;
            _c = c;
        }

        public long Sum() => _a + _b + _c;
    }

    static int Main()
    {
        if (sizeof(AllPublic) != sizeof(Mixed)) return 1;
        if (sizeof(AllPublic) != sizeof(AllPrivate)) return 2;
        if (Comptime(() => TypeInfo.Of<Mixed>().Fields.Length) != 3) return 3;
        if (Comptime(() => TypeInfo.Of<AllPublic>().Fields[1].Offset) != Comptime(() => TypeInfo.Of<Mixed>().Fields[1].Offset)) return 4;
        if (Comptime(() => TypeInfo.Of<AllPublic>().Fields[2].Offset) != Comptime(() => TypeInfo.Of<AllPrivate>().Fields[2].Offset)) return 5;
        return new AllPrivate(1, 2, 3).Sum() == 6 ? 0 : 6;
    }
}
