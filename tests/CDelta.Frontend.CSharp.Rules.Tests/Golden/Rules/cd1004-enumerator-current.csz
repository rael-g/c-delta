static class Program
{
    struct Good
    {
        public int Value;

        public readonly int Current => Value;

        public bool MoveNext() => false;
    }

    struct NoMoveNext
    {
        public int Value;

        public readonly int Current => Value;
    }

    struct Auto
    {
        public int Current { get; }

        public bool MoveNext() => false;
    }

    struct Settable
    {
        public int Value;

        public int Current
        {
            get => Value;
            set => Value = value;
        }

        public bool MoveNext() => false;
    }
}
