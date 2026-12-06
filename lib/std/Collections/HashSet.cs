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
