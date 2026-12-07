using System.Collections.Generic;

namespace Std;

/// <summary>A hash set over an allocator; it enumerates in insertion order and must be disposed.</summary>
public struct HashSet<T> : IDisposable
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public HashSet<T, EqualityComparer<T>> _set;

    /// <summary>Makes an empty set that allocates from <c>allocator</c> and compares items by the std's equality.</summary>
    public HashSet(IAllocator allocator)
    {
        _set = new HashSet<T, EqualityComparer<T>>(allocator, EqualityComparer<T>.Default);
    }

    /// <summary>Returns the number of items.</summary>
    public readonly int Count() => _set.Count();

    /// <summary>Adds <c>item</c> and returns whether it was absent; panics when memory runs out.</summary>
    [AllocationPanic]
    public bool Add(T item) => _set.Add(item);

    /// <summary>Adds <c>item</c> without allocating and returns whether it was absent, or returns <c>CapacityExceeded</c>.</summary>
    public Result<bool, CollectionError> AddWithinCapacity(T item) => _set.AddWithinCapacity(item);

    /// <summary>Reserves room for <c>capacity</c> items and returns the capacity reached, or <c>OutOfMemory</c>.</summary>
    public Result<int, AllocError> EnsureCapacity(int capacity) => _set.EnsureCapacity(capacity);

    /// <summary>Returns whether <c>item</c> is present.</summary>
    public bool Contains(T item) => _set.Contains(item);

    /// <summary>Removes <c>item</c> and returns whether it was present; the last item moves into its place.</summary>
    public bool Remove(T item) => _set.Remove(item);

    /// <summary>Removes every item and keeps the memory.</summary>
    public void Clear() => _set.Clear();

    /// <summary>Returns an enumerator over the items in insertion order; changing the set while it is in use is illegal behavior.</summary>
    public Enumerator GetEnumerator() => new Enumerator { _inner = _set.GetEnumerator() };

    /// <summary>Gives the memory back to the allocator.</summary>
    public void Dispose() => _set.Dispose();

    /// <summary>The enumerator of a set.</summary>
    public struct Enumerator
    {
        /// <summary>State of the implementation; not part of the contract.</summary>
        public HashSet<T, EqualityComparer<T>>.Enumerator _inner;

        /// <summary>The current item.</summary>
        public readonly T Current => _inner.Current;

        /// <summary>Advances to the next item and returns whether there is one.</summary>
        public bool MoveNext() => _inner.MoveNext();
    }
}

static unsafe class DefaultHashSetTests
{
    private const int Room = 65536;

    [Test]
    static Result ItDelegatesToTheSetOfTheDefaultComparer()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int>(Interface<IAllocator>.Of(ref backing));
        Assert.True(set.Add(1)).Try();
        Assert.False(set.Add(1)).Try();
        Assert.True(set.Add(2)).Try();
        Assert.True(set.Contains(2)).Try();
        Assert.True(set.Remove(2)).Try();
        Assert.False(set.Remove(2)).Try();
        Assert.Equal(1, set.Count()).Try();
        int sum = 0;
        foreach (int item in set)
        {
            sum += item;
        }

        Assert.Equal(1, sum).Try();
        set.Clear();
        Assert.Equal(0, set.Count()).Try();
        set.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result ReservationAndWithinCapacityAdds()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var set = new HashSet<int>(Interface<IAllocator>.Of(ref backing));
        Assert.Error(CollectionError.CapacityExceeded, set.AddWithinCapacity(1)).Try();
        Assert.True(Assert.Ok(set.EnsureCapacity(4)).Try() >= 4).Try();
        Assert.True(Assert.Ok(set.AddWithinCapacity(1)).Try()).Try();
        Assert.False(Assert.Ok(set.AddWithinCapacity(1)).Try()).Try();
        set.Dispose();
        return default;
    }
}
