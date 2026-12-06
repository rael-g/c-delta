using System.Collections.Generic;

namespace Std;

/// <summary>A hash table from keys to values over an allocator; it enumerates in insertion order and must be disposed.</summary>
public struct Dictionary<TKey, TValue> : IDisposable
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Dictionary<TKey, TValue, EqualityComparer<TKey>> _table;

    /// <summary>Makes an empty dictionary that allocates from <c>allocator</c> and compares keys by the std's equality.</summary>
    public Dictionary(IAllocator allocator)
    {
        _table = new Dictionary<TKey, TValue, EqualityComparer<TKey>>(allocator, EqualityComparer<TKey>.Default);
    }

    /// <summary>Returns the number of entries.</summary>
    public readonly int Count() => _table.Count();

    /// <summary>Returns the value of <c>key</c>; a missing key is illegal behavior.</summary>
    public TValue this[TKey key] => _table[key];

    /// <summary>Adds <c>key</c> with <c>value</c>, or returns <c>DuplicateKey</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public Result<Void, CollectionError> Add(TKey key, TValue value) => _table.Add(key, value);

    /// <summary>Adds <c>key</c> with <c>value</c> and returns true, or returns false when the key is present; panics when memory runs out.</summary>
    [AllocationPanic]
    public bool TryAdd(TKey key, TValue value) => _table.TryAdd(key, value);

    /// <summary>Returns a reference to the value of <c>key</c>, adding it with a default value when absent, and sets <c>exists</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public ref TValue GetValueRefOrAddDefault(TKey key, out bool exists) => ref _table.GetValueRefOrAddDefault(key, out exists);

    /// <summary>Adds <c>key</c> with <c>value</c> without allocating, or returns <c>DuplicateKey</c> or <c>CapacityExceeded</c>.</summary>
    public Result<Void, CollectionError> AddWithinCapacity(TKey key, TValue value) => _table.AddWithinCapacity(key, value);

    /// <summary>Reserves room for <c>capacity</c> entries and returns the capacity reached, or <c>OutOfMemory</c>.</summary>
    public Result<int, AllocError> EnsureCapacity(int capacity) => _table.EnsureCapacity(capacity);

    /// <summary>Returns a reference to the value of <c>key</c>, or a null reference when absent.</summary>
    public ref TValue GetValueRefOrNullRef(TKey key) => ref _table.GetValueRefOrNullRef(key);

    /// <summary>Returns whether <c>key</c> is present and sets <c>value</c> to its value.</summary>
    public bool TryGetValue(TKey key, out TValue value) => _table.TryGetValue(key, out value);

    /// <summary>Returns the value of <c>key</c>, or the default value when absent.</summary>
    public TValue GetValueOrDefault(TKey key) => _table.GetValueOrDefault(key);

    /// <summary>Returns whether <c>key</c> is present.</summary>
    public bool ContainsKey(TKey key) => _table.ContainsKey(key);

    /// <summary>Removes <c>key</c> and returns whether it was present; the last entry moves into its place.</summary>
    public bool Remove(TKey key) => _table.Remove(key);

    /// <summary>Removes <c>key</c>, returns whether it was present and sets <c>value</c> to its value; the last entry moves into its place.</summary>
    public bool Remove(TKey key, out TValue value) => _table.Remove(key, out value);

    /// <summary>Removes every entry and keeps the memory.</summary>
    public void Clear() => _table.Clear();

    /// <summary>Returns an enumerator over the entries in insertion order; changing the dictionary while it is in use is illegal behavior.</summary>
    public Enumerator GetEnumerator() => new Enumerator { _inner = _table.GetEnumerator() };

    /// <summary>Gives the memory back to the allocator.</summary>
    public void Dispose() => _table.Dispose();

    /// <summary>The enumerator of a dictionary.</summary>
    public struct Enumerator
    {
        /// <summary>State of the implementation; not part of the contract.</summary>
        public Dictionary<TKey, TValue, EqualityComparer<TKey>>.Enumerator _inner;

        /// <summary>The current entry.</summary>
        public readonly KeyValuePair<TKey, TValue> Current => _inner.Current;

        /// <summary>Advances to the next entry and returns whether there is one.</summary>
        public bool MoveNext() => _inner.MoveNext();
    }
}
