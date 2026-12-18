using System.Collections.Generic;

static class Program
{
    struct Vault
    {
        int _code;
        internal long _seed;

        public Vault(int code, long seed)
        {
            _code = code;
            _seed = seed;
        }
    }

    static bool Same<T>(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);

    static int Hash<T>(T value) => EqualityComparer<T>.Default.GetHashCode(value);

    static int Main()
    {
        if (!Same(new Vault(1, 2), new Vault(1, 2))) return 1;
        if (Same(new Vault(1, 2), new Vault(9, 2))) return 2;
        if (Same(new Vault(1, 2), new Vault(1, 9))) return 3;
        return Hash(new Vault(1, 2)) == Hash(new Vault(1, 2)) ? 0 : 4;
    }
}
