using System.Collections.Generic;

namespace Std;

public struct KeyValuePair<TKey, TValue>
{
    public TKey Key;
    public TValue Value;
}

public unsafe struct Dictionary<TKey, TValue, TComparer> : IDisposable where TComparer : IEqualityComparer<TKey>
{
    private const int None = -1;

    public IAllocator _allocator;
    public TComparer _comparer;
    public Span<int> _buckets;
    public Span<KeyValuePair<TKey, TValue>> _pairs;
    public Span<int> _hashes;
    public Span<int> _next;
    public int _count;
    public int _version;

    public Dictionary(IAllocator allocator, TComparer comparer)
    {
        _allocator = allocator;
        _comparer = comparer;
        _buckets = default;
        _pairs = default;
        _hashes = default;
        _next = default;
        _count = 0;
        _version = 0;
    }

    public readonly int Count() => _count;

    public TValue this[TKey key]
    {
        get
        {
            int index = Find(key);
            if (index == None)
            {
                Defect.Illegal("key not found"u8);
            }

            return _pairs[index].Value;
        }
    }

    [AllocationPanic]
    public Result<Void, CollectionError> Add(TKey key, TValue value)
    {
        if (!TryAdd(key, value))
        {
            return CollectionError.DuplicateKey;
        }

        return default;
    }

    [AllocationPanic]
    public bool TryAdd(TKey key, TValue value)
    {
        ref TValue slot = ref GetValueRefOrAddDefault(key, out bool exists);
        if (!exists)
        {
            slot = value;
        }

        return !exists;
    }

    [AllocationPanic]
    public ref TValue GetValueRefOrAddDefault(TKey key, out bool exists)
    {
        int index = Find(key);
        exists = index != None;
        if (!exists)
        {
            if (_count == _pairs.Length && EnsureCapacity(_count + 1).IsError)
            {
                Storage.OutOfMemory();
            }

            index = Append(key, default);
        }

        return ref _pairs[index].Value;
    }

    public Result<Void, CollectionError> AddWithinCapacity(TKey key, TValue value)
    {
        if (Find(key) != None)
        {
            return CollectionError.DuplicateKey;
        }

        if (_count == _pairs.Length)
        {
            return CollectionError.CapacityExceeded;
        }

        _ = Append(key, value);
        return default;
    }

    public Result<int, AllocError> EnsureCapacity(int capacity)
    {
        if (capacity <= _pairs.Length)
        {
            return _pairs.Length;
        }

        int length = Storage.Grown(_pairs.Length, capacity);
        if (!Mem.AllocSpan<KeyValuePair<TKey, TValue>>(_allocator, length).TryGet(out Span<KeyValuePair<TKey, TValue>> pairs, out AllocError error))
        {
            return error;
        }

        if (!Mem.AllocSpan<int>(_allocator, length).TryGet(out Span<int> buckets, out error))
        {
            Mem.FreeSpan<KeyValuePair<TKey, TValue>>(_allocator, pairs);
            return error;
        }

        if (!Mem.AllocSpan<int>(_allocator, length).TryGet(out Span<int> hashes, out error))
        {
            Mem.FreeSpan<KeyValuePair<TKey, TValue>>(_allocator, pairs);
            Mem.FreeSpan<int>(_allocator, buckets);
            return error;
        }

        if (!Mem.AllocSpan<int>(_allocator, length).TryGet(out Span<int> next, out error))
        {
            Mem.FreeSpan<KeyValuePair<TKey, TValue>>(_allocator, pairs);
            Mem.FreeSpan<int>(_allocator, buckets);
            Mem.FreeSpan<int>(_allocator, hashes);
            return error;
        }

        Mem.Copy<KeyValuePair<TKey, TValue>>(_pairs.Slice(0, _count), pairs);
        Mem.Copy<int>(_hashes.Slice(0, _count), hashes);
        Release();
        _pairs = pairs;
        _buckets = buckets;
        _hashes = hashes;
        _next = next;
        Mem.Set(_buckets, None);
        for (int i = 0; i < _count; i++)
        {
            Link(i);
        }

        _version++;
        return length;
    }

    public ref TValue GetValueRefOrNullRef(TKey key)
    {
        int index = Find(key);
        if (index == None)
        {
            return ref Unsafe.NullRef<TValue>();
        }

        return ref _pairs[index].Value;
    }

    public bool TryGetValue(TKey key, out TValue value)
    {
        int index = Find(key);
        if (index == None)
        {
            value = default;
            return false;
        }

        value = _pairs[index].Value;
        return true;
    }

    public TValue GetValueOrDefault(TKey key)
    {
        _ = TryGetValue(key, out TValue value);
        return value;
    }

    public bool ContainsKey(TKey key) => Find(key) != None;

    public bool Remove(TKey key) => Remove(key, out _);

    public bool Remove(TKey key, out TValue value)
    {
        int index = Find(key);
        if (index == None)
        {
            value = default;
            return false;
        }

        value = _pairs[index].Value;
        Unlink(index);
        int last = _count - 1;
        if (index != last)
        {
            Unlink(last);
            _pairs[index] = _pairs[last];
            _hashes[index] = _hashes[last];
            Link(index);
        }

        _count = last;
        _version++;
        return true;
    }

    public void Clear()
    {
        Mem.Set(_buckets, None);
        _count = 0;
        _version++;
    }

    public Enumerator GetEnumerator()
    {
        fixed (int* current = &_version)
        {
            return new Enumerator
            {
                _pairs = _pairs.Slice(0, _count),
                _current = current,
                _expected = _version,
                _index = None,
            };
        }
    }

    public void Dispose()
    {
        Release();
        _pairs = default;
        _buckets = default;
        _hashes = default;
        _next = default;
        _count = 0;
    }

    private void Release()
    {
        Mem.FreeSpan<KeyValuePair<TKey, TValue>>(_allocator, _pairs);
        Mem.FreeSpan<int>(_allocator, _buckets);
        Mem.FreeSpan<int>(_allocator, _hashes);
        Mem.FreeSpan<int>(_allocator, _next);
    }

    private int Bucket(int hash) => (int)(unchecked((uint)hash) % (uint)_buckets.Length);

    private int Find(TKey key)
    {
        if (_count == 0)
        {
            return None;
        }

        int hash = _comparer.GetHashCode(key);
        for (int i = _buckets[Bucket(hash)]; i != None; i = _next[i])
        {
            if (_hashes[i] == hash && _comparer.Equals(_pairs[i].Key, key))
            {
                return i;
            }
        }

        return None;
    }

    private int Append(TKey key, TValue value)
    {
        int index = _count;
        _pairs[index] = new KeyValuePair<TKey, TValue> { Key = key, Value = value };
        _hashes[index] = _comparer.GetHashCode(key);
        Link(index);
        _count++;
        _version++;
        return index;
    }

    private void Link(int index)
    {
        int bucket = Bucket(_hashes[index]);
        _next[index] = _buckets[bucket];
        _buckets[bucket] = index;
    }

    private void Unlink(int index)
    {
        int bucket = Bucket(_hashes[index]);
        if (_buckets[bucket] == index)
        {
            _buckets[bucket] = _next[index];
            return;
        }

        int previous = _buckets[bucket];
        while (_next[previous] != index)
        {
            previous = _next[previous];
        }

        _next[previous] = _next[index];
    }

    public struct Enumerator
    {
        public Span<KeyValuePair<TKey, TValue>> _pairs;
        public int* _current;
        public int _expected;
        public int _index;

        public readonly KeyValuePair<TKey, TValue> Current => _pairs[_index];

        public bool MoveNext()
        {
            Storage.CheckVersion(_current, _expected);
            _index++;
            return _index < _pairs.Length;
        }
    }
}
