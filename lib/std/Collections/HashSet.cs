using System.Collections.Generic;

namespace Std;

/// <summary>A hash set over an allocator; it enumerates in insertion order and must be disposed.</summary>
public struct HashSet<T, TComparer> : IDisposable where TComparer : IEqualityComparer<T>
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Dictionary<T, bool, TComparer> _table;

    /// <summary>Makes an empty set that allocates from <c>allocator</c> and compares and hashes items with <c>comparer</c>.</summary>
    public HashSet(IAllocator allocator, TComparer comparer)
    {
        _table = new Dictionary<T, bool, TComparer>(allocator, comparer);
    }

    /// <summary>Returns the number of items.</summary>
    public readonly int Count() => _table.Count();

    /// <summary>Adds <c>item</c> and returns whether it was absent; panics when memory runs out.</summary>
    [AllocationPanic]
    public bool Add(T item) => _table.TryAdd(item, true);

    /// <summary>Adds <c>item</c> without allocating and returns whether it was absent, or returns <c>CapacityExceeded</c>.</summary>
    public Result<bool, CollectionError> AddWithinCapacity(T item)
    {
        if (_table.ContainsKey(item))
        {
            return false;
        }

        Result<Void, CollectionError> added = _table.AddWithinCapacity(item, true);
        if (added.IsError)
        {
            return added.Error;
        }

        return true;
    }

    /// <summary>Reserves room for <c>capacity</c> items and returns the capacity reached, or <c>OutOfMemory</c>.</summary>
    public Result<int, AllocError> EnsureCapacity(int capacity) => _table.EnsureCapacity(capacity);

    /// <summary>Returns whether <c>item</c> is present.</summary>
    public bool Contains(T item) => _table.ContainsKey(item);

    /// <summary>Removes <c>item</c> and returns whether it was present; the last item moves into its place.</summary>
    public bool Remove(T item) => _table.Remove(item);

    /// <summary>Removes every item and keeps the memory.</summary>
    public void Clear() => _table.Clear();

    /// <summary>Returns an enumerator over the items in insertion order; changing the set while it is in use is illegal behavior.</summary>
    public Enumerator GetEnumerator() => new Enumerator { _inner = _table.GetEnumerator() };

    /// <summary>Gives the memory back to the allocator.</summary>
    public void Dispose() => _table.Dispose();

    /// <summary>The enumerator of a set.</summary>
    public struct Enumerator
    {
        /// <summary>State of the implementation; not part of the contract.</summary>
        public Dictionary<T, bool, TComparer>.Enumerator _inner;

        /// <summary>The current item.</summary>
        public readonly T Current => _inner.Current.Key;

        /// <summary>Advances to the next item and returns whether there is one.</summary>
        public bool MoveNext() => _inner.MoveNext();
    }
}

static unsafe class HashSetTests
{
    private const int Room = 65536;

    [Test]
    static Result AddReportsWhetherTheItemWasAbsent()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        Assert.Equal(0, set.Count()).Try();
        Assert.True(set.Add(5)).Try();
        Assert.False(set.Add(5)).Try();
        Assert.True(set.Contains(5)).Try();
        Assert.False(set.Contains(6)).Try();
        Assert.Equal(1, set.Count()).Try();
        set.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result RemoveReportsWhetherTheItemWasPresent()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        set.Add(5);
        Assert.True(set.Remove(5)).Try();
        Assert.False(set.Remove(5)).Try();
        Assert.False(set.Contains(5)).Try();
        set.Dispose();
        return default;
    }

    [Test]
    static Result AddWithinCapacityReportsAbsenceOrCapacityExceeded()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        Assert.Error(CollectionError.CapacityExceeded, set.AddWithinCapacity(1)).Try();
        int capacity = Assert.Ok(set.EnsureCapacity(2)).Try();
        Assert.True(capacity >= 2).Try();
        Assert.True(Assert.Ok(set.AddWithinCapacity(1)).Try()).Try();
        Assert.False(Assert.Ok(set.AddWithinCapacity(1)).Try()).Try();
        for (int i = 2; i <= capacity; i++)
        {
            set.AddWithinCapacity(i).Try();
        }

        Assert.Error(CollectionError.CapacityExceeded, set.AddWithinCapacity(capacity + 1)).Try();
        Assert.False(Assert.Ok(set.AddWithinCapacity(1)).Try()).Try();
        set.Dispose();
        return default;
    }

    [Test]
    static Result ClearAndEnumerateVisitEveryItemOnce()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        for (int i = 1; i <= 10; i++)
        {
            set.Add(i);
        }

        int sum = 0;
        int visits = 0;
        foreach (int item in set)
        {
            sum += item;
            visits++;
        }

        Assert.Equal(55, sum).Try();
        Assert.Equal(10, visits).Try();
        set.Clear();
        Assert.Equal(0, set.Count()).Try();
        Assert.False(set.Contains(3)).Try();
        set.Dispose();
        return default;
    }

    [Test]
    static Result ACustomComparerDecidesItemEquality()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int, ModuloComparer>(Interface<IAllocator>.Of(ref backing), new ModuloComparer { Modulus = 4 });
        Assert.True(set.Add(1)).Try();
        Assert.False(set.Add(5)).Try();
        Assert.True(set.Contains(9)).Try();
        Assert.Equal(1, set.Count()).Try();
        set.Dispose();
        return default;
    }

    [Test]
    static Result EnsureCapacityReportsOutOfMemory()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        backing.FailAfter = 0;
        Assert.Error(AllocError.OutOfMemory, set.EnsureCapacity(10)).Try();
        set.Dispose();
        return default;
    }
}
