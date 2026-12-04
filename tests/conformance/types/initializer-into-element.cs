using CDelta;
using Std;
using System;

struct P<T> { public T A; public int B; }
struct Q { public int A; public int B; }

static class Program
{
    public static Q Held;
    static ref Q Get() => ref Held;
    static void Put<T>(Span<P<T>> s, int i, T a) => s[i] = new P<T> { A = a, B = 2 };

    static unsafe int Main()
    {
        var c = new CAllocator();
        IAllocator allocator = Interface<IAllocator>.Of(ref c);
        if (!Mem.AllocSpan<Q>(allocator, 3).TryGet(out Span<Q> q, out _)) return 9;
        q[1] = new Q { A = 5, B = 2 };
        if (q[1].A != 5) return 1;
        q[^1] = new Q { A = 6, B = 2 };
        if (q[2].A != 6) return 2;
        if (!Mem.AllocSpan<P<int>>(allocator, 2).TryGet(out Span<P<int>> s, out _)) return 9;
        Put(s, 0, 7);
        if (s[0].A != 7) return 3;
        Get() = new Q { A = 8 };
        if (Held.A != 8) return 4;
        Q local = default;
        Q* p = &local;
        *p = new Q { A = 9 };
        if (local.A != 9) return 5;
        p[0] = new Q { A = 10 };
        if (local.A != 10) return 6;
        p->A = new Q { A = 11 }.A;
        if (local.A != 11) return 7;
        Mem.FreeSpan<Q>(allocator, q);
        Mem.FreeSpan<P<int>>(allocator, s);
        return 0;
    }
}
