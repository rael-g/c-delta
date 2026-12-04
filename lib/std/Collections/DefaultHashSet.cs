using System.Collections.Generic;

namespace Std;

public struct HashSet<T> : IDisposable
{
    public HashSet<T, EqualityComparer<T>> _set;

    public HashSet(IAllocator allocator)
    {
        _set = new HashSet<T, EqualityComparer<T>>(allocator, EqualityComparer<T>.Default);
    }

    public readonly int Count() => _set.Count();

    [AllocationPanic]
    public bool Add(T item) => _set.Add(item);

    public Result<bool, CollectionError> AddWithinCapacity(T item) => _set.AddWithinCapacity(item);

    public Result<int, AllocError> EnsureCapacity(int capacity) => _set.EnsureCapacity(capacity);

    public bool Contains(T item) => _set.Contains(item);

    public bool Remove(T item) => _set.Remove(item);

    public void Clear() => _set.Clear();

    public Enumerator GetEnumerator() => new Enumerator { _inner = _set.GetEnumerator() };

    public void Dispose() => _set.Dispose();

    public struct Enumerator
    {
        public HashSet<T, EqualityComparer<T>>.Enumerator _inner;

        public readonly T Current => _inner.Current;

        public bool MoveNext() => _inner.MoveNext();
    }
}
