namespace Std;

public unsafe struct List<T> : IDisposable
{
    public IAllocator _allocator;
    public Span<T> _items;
    public int _count;
    public int _version;

    public List(IAllocator allocator)
    {
        _allocator = allocator;
        _items = default;
        _count = 0;
        _version = 0;
    }

    public readonly int Count() => _count;

    public readonly int Capacity() => _items.Length;

    public ref T this[int index] => ref _items.Slice(0, _count)[index];

    public readonly Span<T> AsSpan() => _items.Slice(0, _count);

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

    public void TrimExcess()
    {
        if (_count < _items.Length)
        {
            _items = Storage.Shrink(_allocator, _items, _count);
            _version++;
        }
    }

    public readonly bool Contains(T item) => IndexOf(item) >= 0;

    public readonly int IndexOf(T item) => Mem.IndexOf<T>(AsSpan(), item);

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

    public void RemoveAt(int index) => RemoveRange(index, 1);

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

    public void Clear()
    {
        _count = 0;
        _version++;
    }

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

    public void Dispose()
    {
        Mem.FreeSpan<T>(_allocator, _items);
        _items = default;
        _count = 0;
    }

    public struct Enumerator
    {
        public Span<T> _items;
        public int* _current;
        public int _expected;
        public int _index;

        public readonly T Current => _items[_index];

        public bool MoveNext()
        {
            Storage.CheckVersion(_current, _expected);
            _index++;
            return _index < _items.Length;
        }
    }
}
