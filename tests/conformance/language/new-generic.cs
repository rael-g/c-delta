static class Program
{
    public struct Declared
    {
        public int Value;

        public Declared()
        {
            Value = 5;
        }
    }

    public struct Plain
    {
        public int Value;
    }

    public struct Box<T>
        where T : unmanaged
    {
        public int Size;
        public T Item;

        public unsafe Box()
        {
            Size = sizeof(T);
            Item = default;
        }
    }

    static T Make<T>()
        where T : new()
    {
        return new T();
    }

    static T Value<T>()
        where T : struct
    {
        T made = new T();
        return made;
    }

    static int Discard<T>()
        where T : new()
    {
        new T();
        return 1;
    }

    static int Main()
    {
        if (Make<Declared>().Value != 5)
        {
            return 1;
        }

        if (Value<Plain>().Value != 0)
        {
            return 2;
        }

        Box<long> box = Make<Box<long>>();
        if (box.Size != 8 || box.Item != 0)
        {
            return 3;
        }

        if (Make<int>() != 0 || Value<bool>())
        {
            return 4;
        }

        if (Discard<Declared>() != 1)
        {
            return 5;
        }

        return 0;
    }
}
