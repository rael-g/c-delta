using System.Collections.Generic;

static class Program
{
    struct Modular : IEquatable<Modular>
    {
        public int Value;

        public readonly bool Equals(Modular other) => Value % 10 == other.Value % 10;
    }

    static int Hash<T>(T value) => EqualityComparer<T>.Default.GetHashCode(value);

    static int Main() => Hash(new Modular { Value = 1 });
}
