static class Program
{
    public struct Outer
    {
        public struct Inner
        {
            public int Value;
        }

        public enum Kind
        {
            None,
        }
    }

    public struct Box<T>
        where T : unmanaged
    {
        public T Item;

        public struct Tag
        {
            public T Marked;
        }
    }

    static bool DeclaredInOuter<T>() => TypeInfo.Of<T>().DeclaringType is { } outer && outer == TypeInfo.Of<Outer>();

    static bool DeclaredInBox() => TypeInfo.Of<Box<long>.Tag>().DeclaringType is { } box && box == TypeInfo.Of<Box<long>>();

    static bool Top() => TypeInfo.Of<Outer>().DeclaringType == null && TypeInfo.Of<int>().DeclaringType == null;

    static int Main()
    {
        if (!Comptime(() => DeclaredInOuter<Outer.Inner>()))
            return 1;
        if (!Comptime(() => DeclaredInOuter<Outer.Kind>()))
            return 2;
        if (!Comptime(() => DeclaredInBox()))
            return 3;
        if (!Comptime(() => Top()))
            return 4;
        var tag = new Box<long>.Tag { Marked = 0 };
        var inner = new Outer.Inner { Value = 0 };
        return inner.Value + (int)tag.Marked;
    }
}
