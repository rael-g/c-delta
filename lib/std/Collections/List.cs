namespace Std;

/// <summary>A growable array over an allocator; it grows by doubling and must be disposed.</summary>
public unsafe struct List<T> : IDisposable
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public IAllocator _allocator;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<T> _items;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _count;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _version;

    /// <summary>Makes an empty list that allocates from <c>allocator</c>.</summary>
    public List(IAllocator allocator)
    {
        _allocator = allocator;
        _items = default;
        _count = 0;
        _version = 0;
    }

    /// <summary>Returns the number of items.</summary>
    public readonly int Count() => _count;

    /// <summary>Returns the number of items the list holds before it grows.</summary>
    public readonly int Capacity() => _items.Length;

    /// <summary>A reference to the item at <c>index</c>; an index out of range is illegal behavior.</summary>
    public ref T this[int index] => ref _items.Slice(0, _count)[index];

    /// <summary>Returns the items in use; it is valid until the next call that adds or removes.</summary>
    public readonly Span<T> AsSpan() => _items.Slice(0, _count);

    /// <summary>Appends <c>item</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public void Add(T item)
    {
        if (_count == _items.Length && EnsureCapacity(_count + 1).IsError)
        {
            Storage.OutOfMemory();
        }

        _items[_count] = item;
        _count++;
        _version++;
    }

    /// <summary>Appends <c>items</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public void AddRange(ReadOnlySpan<T> items)
    {
        int wanted = checked(_count + items.Length);
        if (wanted > _items.Length)
        {
            if (!Mem.AllocSpan<T>(_allocator, Storage.Grown(_items.Length, wanted)).TryGet(out Span<T> grown, out _))
            {
                Storage.OutOfMemory();
            }

            Mem.Copy<T>(AsSpan(), grown);
            Mem.Copy(items, grown.Slice(_count));
            Mem.FreeSpan<T>(_allocator, _items);
            _items = grown;
        }
        else
        {
            Mem.Copy(items, _items.Slice(_count));
        }

        _count = wanted;
        _version++;
    }

    /// <summary>Inserts <c>item</c> at <c>index</c>, moving the items after it; panics when memory runs out.</summary>
    [AllocationPanic]
    public void Insert(int index, T item)
    {
        if (index < 0 || index > _count)
        {
            Defect.Illegal("index out of bounds"u8);
        }

        Add(item);
        for (int i = _count - 1; i > index; i--)
        {
            _items[i] = _items[i - 1];
        }

        _items[index] = item;
    }

    /// <summary>Appends <c>item</c> without allocating, or returns <c>CapacityExceeded</c>.</summary>
    public Result<Void, CollectionError> AddWithinCapacity(T item)
    {
        if (_count == _items.Length)
        {
            return CollectionError.CapacityExceeded;
        }

        _items[_count] = item;
        _count++;
        _version++;
        return default;
    }

    /// <summary>Reserves room for <c>capacity</c> items and returns the capacity reached, or <c>OutOfMemory</c>.</summary>
    public Result<int, AllocError> EnsureCapacity(int capacity)
    {
        if (capacity > _items.Length)
        {
            if (!Mem.AllocSpan<T>(_allocator, Storage.Grown(_items.Length, capacity)).TryGet(out Span<T> grown, out AllocError error))
            {
                return error;
            }

            Mem.Copy<T>(AsSpan(), grown);
            Mem.FreeSpan<T>(_allocator, _items);
            _items = grown;
            _version++;
        }

        return _items.Length;
    }

    /// <summary>Shrinks the capacity to the count, keeping the memory when the allocator refuses.</summary>
    public void TrimExcess()
    {
        if (_count < _items.Length)
        {
            _items = Storage.Shrink(_allocator, _items, _count);
            _version++;
        }
    }

    /// <summary>Returns whether <c>item</c> is present, by the std's equality.</summary>
    public readonly bool Contains(T item) => IndexOf(item) >= 0;

    /// <summary>Returns the index of the first <c>item</c> by the std's equality, or -1.</summary>
    public readonly int IndexOf(T item) => Mem.IndexOf<T>(AsSpan(), item);

    /// <summary>Removes the first <c>item</c> and returns whether it was present.</summary>
    public bool Remove(T item)
    {
        int index = IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    /// <summary>Removes the item at <c>index</c>, moving the items after it.</summary>
    public void RemoveAt(int index) => RemoveRange(index, 1);

    /// <summary>Removes <c>count</c> items from <c>index</c>, moving the items after them.</summary>
    public void RemoveRange(int index, int count)
    {
        Span<T> used = AsSpan();
        _ = used.Slice(index, count);
        for (int i = index + count; i < _count; i++)
        {
            used[i - count] = used[i];
        }

        _count -= count;
        _version++;
    }

    /// <summary>Removes every item and keeps the memory.</summary>
    public void Clear()
    {
        _count = 0;
        _version++;
    }

    /// <summary>Returns an enumerator over the items; adding or removing while it is in use is illegal behavior.</summary>
    public Enumerator GetEnumerator()
    {
        fixed (int* current = &_version)
        {
            return new Enumerator
            {
                _items = AsSpan(),
                _current = current,
                _expected = _version,
                _index = -1,
            };
        }
    }

    /// <summary>Gives the memory back to the allocator.</summary>
    public void Dispose()
    {
        Mem.FreeSpan<T>(_allocator, _items);
        _items = default;
        _count = 0;
    }

    /// <summary>The enumerator of a list.</summary>
    public struct Enumerator
    {
        /// <summary>State of the implementation; not part of the contract.</summary>
        public Span<T> _items;
        /// <summary>State of the implementation; not part of the contract.</summary>
        public int* _current;
        /// <summary>State of the implementation; not part of the contract.</summary>
        public int _expected;
        /// <summary>State of the implementation; not part of the contract.</summary>
        public int _index;

        /// <summary>A reference to the current item.</summary>
        public readonly T Current => _items[_index];

        /// <summary>Advances to the next item and returns whether there is one.</summary>
        public bool MoveNext()
        {
            Storage.CheckVersion(_current, _expected);
            _index++;
            return _index < _items.Length;
        }
    }
}
