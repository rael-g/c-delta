using System.Collections.Generic;

namespace Std;

public struct HashSet<T, TComparer> : IDisposable where TComparer : IEqualityComparer<T>
{
    public Dictionary<T, bool, TComparer> _table;

    public HashSet(IAllocator allocator, TComparer comparer)
    {
        _table = new Dictionary<T, bool, TComparer>(allocator, comparer);
    }

    public readonly int Count() => _table.Count();

    [AllocationPanic]
    public bool Add(T item) => _table.TryAdd(item, true);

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

    public Result<int, AllocError> EnsureCapacity(int capacity) => _table.EnsureCapacity(capacity);

    public bool Contains(T item) => _table.ContainsKey(item);

    public bool Remove(T item) => _table.Remove(item);

    public void Clear() => _table.Clear();

    public Enumerator GetEnumerator() => new Enumerator { _inner = _table.GetEnumerator() };

    public void Dispose() => _table.Dispose();

    public struct Enumerator
    {
        public Dictionary<T, bool, TComparer>.Enumerator _inner;

        public readonly T Current => _inner.Current.Key;

        public bool MoveNext() => _inner.MoveNext();
    }
}
