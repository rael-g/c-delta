using System.Collections.Generic;

namespace Std;

public struct Dictionary<TKey, TValue> : IDisposable
{
    public Dictionary<TKey, TValue, EqualityComparer<TKey>> _table;

    public Dictionary(IAllocator allocator)
    {
        _table = new Dictionary<TKey, TValue, EqualityComparer<TKey>>(allocator, EqualityComparer<TKey>.Default);
    }

    public readonly int Count() => _table.Count();

    public TValue this[TKey key] => _table[key];

    [AllocationPanic]
    public Result<Void, CollectionError> Add(TKey key, TValue value) => _table.Add(key, value);

    [AllocationPanic]
    public bool TryAdd(TKey key, TValue value) => _table.TryAdd(key, value);

    [AllocationPanic]
    public ref TValue GetValueRefOrAddDefault(TKey key, out bool exists) => ref _table.GetValueRefOrAddDefault(key, out exists);

    public Result<Void, CollectionError> AddWithinCapacity(TKey key, TValue value) => _table.AddWithinCapacity(key, value);

    public Result<int, AllocError> EnsureCapacity(int capacity) => _table.EnsureCapacity(capacity);

    public ref TValue GetValueRefOrNullRef(TKey key) => ref _table.GetValueRefOrNullRef(key);

    public bool TryGetValue(TKey key, out TValue value) => _table.TryGetValue(key, out value);

    public TValue GetValueOrDefault(TKey key) => _table.GetValueOrDefault(key);

    public bool ContainsKey(TKey key) => _table.ContainsKey(key);

    public bool Remove(TKey key) => _table.Remove(key);

    public bool Remove(TKey key, out TValue value) => _table.Remove(key, out value);

    public void Clear() => _table.Clear();

    public Enumerator GetEnumerator() => new Enumerator { _inner = _table.GetEnumerator() };

    public void Dispose() => _table.Dispose();

    public struct Enumerator
    {
        public Dictionary<TKey, TValue, EqualityComparer<TKey>>.Enumerator _inner;

        public readonly KeyValuePair<TKey, TValue> Current => _inner.Current;

        public bool MoveNext() => _inner.MoveNext();
    }
}
