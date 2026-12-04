static class Program
{
    struct Box<T>
    {
        public T Value;

        public readonly View Open() => new View { Held = Value };

        public struct View
        {
            public T Held;

            public readonly T Get() => Held;
        }

        public struct Pair<U>
        {
            public T First;
            public U Second;
        }
    }

    static int Main()
    {
        var box = new Box<int> { Value = 5 };
        Box<int>.View view = box.Open();
        var pair = new Box<byte>.Pair<int> { First = 2, Second = 30 };
        return view.Get() + pair.First + pair.Second;
    }
}
