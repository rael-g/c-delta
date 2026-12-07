using System.Collections.Generic;

namespace Std;

/// <summary>A key and its value.</summary>
public struct KeyValuePair<TKey, TValue>
{
    /// <summary>The key.</summary>
    public TKey Key;
    /// <summary>The value.</summary>
    public TValue Value;
}

/// <summary>A hash table from keys to values over an allocator; it enumerates in insertion order and must be disposed.</summary>
public unsafe struct Dictionary<TKey, TValue, TComparer> : IDisposable where TComparer : IEqualityComparer<TKey>
{
    private const int None = -1;

    /// <summary>State of the implementation; not part of the contract.</summary>
    public IAllocator _allocator;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public TComparer _comparer;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<int> _buckets;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<KeyValuePair<TKey, TValue>> _pairs;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<int> _hashes;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<int> _next;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _count;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _version;

    /// <summary>Makes an empty dictionary that allocates from <c>allocator</c> and compares and hashes keys with <c>comparer</c>.</summary>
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

    /// <summary>Returns the number of entries.</summary>
    public readonly int Count() => _count;

    /// <summary>Returns the value of <c>key</c>; a missing key is illegal behavior.</summary>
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

    /// <summary>Adds <c>key</c> with <c>value</c>, or returns <c>DuplicateKey</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public Result<Void, CollectionError> Add(TKey key, TValue value)
    {
        if (!TryAdd(key, value))
        {
            return CollectionError.DuplicateKey;
        }

        return default;
    }

    /// <summary>Adds <c>key</c> with <c>value</c> and returns true, or returns false when the key is present; panics when memory runs out.</summary>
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

    /// <summary>Returns a reference to the value of <c>key</c>, adding it with a default value when absent, and sets <c>exists</c>; panics when memory runs out.</summary>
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

    /// <summary>Adds <c>key</c> with <c>value</c> without allocating, or returns <c>DuplicateKey</c> or <c>CapacityExceeded</c>.</summary>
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

    /// <summary>Reserves room for <c>capacity</c> entries and returns the capacity reached, or <c>OutOfMemory</c>.</summary>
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

    /// <summary>Returns a reference to the value of <c>key</c>, or a null reference when absent.</summary>
    public ref TValue GetValueRefOrNullRef(TKey key)
    {
        int index = Find(key);
        if (index == None)
        {
            return ref Unsafe.NullRef<TValue>();
        }

        return ref _pairs[index].Value;
    }

    /// <summary>Returns whether <c>key</c> is present and sets <c>value</c> to its value.</summary>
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

    /// <summary>Returns the value of <c>key</c>, or the default value when absent.</summary>
    public TValue GetValueOrDefault(TKey key)
    {
        _ = TryGetValue(key, out TValue value);
        return value;
    }

    /// <summary>Returns whether <c>key</c> is present.</summary>
    public bool ContainsKey(TKey key) => Find(key) != None;

    /// <summary>Removes <c>key</c> and returns whether it was present; the last entry moves into its place.</summary>
    public bool Remove(TKey key) => Remove(key, out _);

    /// <summary>Removes <c>key</c>, returns whether it was present and sets <c>value</c> to its value; the last entry moves into its place.</summary>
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

    /// <summary>Removes every entry and keeps the memory.</summary>
    public void Clear()
    {
        Mem.Set(_buckets, None);
        _count = 0;
        _version++;
    }

    /// <summary>Returns an enumerator over the entries in insertion order; changing the dictionary while it is in use is illegal behavior.</summary>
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

    /// <summary>Gives the memory back to the allocator.</summary>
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

    /// <summary>The enumerator of a dictionary.</summary>
    public struct Enumerator
    {
        /// <summary>State of the implementation; not part of the contract.</summary>
        public Span<KeyValuePair<TKey, TValue>> _pairs;
        /// <summary>State of the implementation; not part of the contract.</summary>
        public int* _current;
        /// <summary>State of the implementation; not part of the contract.</summary>
        public int _expected;
        /// <summary>State of the implementation; not part of the contract.</summary>
        public int _index;

        /// <summary>The current entry.</summary>
        public readonly KeyValuePair<TKey, TValue> Current => _pairs[_index];

        /// <summary>Advances to the next entry and returns whether there is one.</summary>
        public bool MoveNext()
        {
            Storage.CheckVersion(_current, _expected);
            _index++;
            return _index < _pairs.Length;
        }
    }
}

internal struct ModuloComparer : IEqualityComparer<int>
{
    public int Modulus;

    public bool Equals(int x, int y) => x % Modulus == y % Modulus;

    public int GetHashCode(int obj) => obj % Modulus;
}

static unsafe class DictionaryTests
{
    private const int Room = 65536;

    [Test]
    static Result NewDictionaryIsEmpty()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        Assert.Equal(0, table.Count()).Try();
        Assert.False(table.ContainsKey(1)).Try();
        foreach (var pair in table)
        {
            return Assert.True(false);
        }

        table.Dispose();
        return Assert.Equal(0, backing.Allocations);
    }

    [Test]
    static Result AddStoresAndReportsDuplicates()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        Assert.False(table.Add(1, 10).IsError).Try();
        Assert.Error(CollectionError.DuplicateKey, table.Add(1, 20)).Try();
        Assert.Equal(10, table[1]).Try();
        Assert.Equal(1, table.Count()).Try();
        table.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result TryAddReportsWhetherItAdded()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        Assert.True(table.TryAdd(1, 10)).Try();
        Assert.False(table.TryAdd(1, 20)).Try();
        Assert.Equal(10, table[1]).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result GetValueRefOrAddDefaultAddsAndGivesAReference()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        table.GetValueRefOrAddDefault(7, out bool existed) = 5;
        Assert.False(existed).Try();
        table.GetValueRefOrAddDefault(7, out existed) += 1;
        Assert.True(existed).Try();
        Assert.Equal(6, table[7]).Try();
        Assert.Equal(1, table.Count()).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result GetValueRefOrNullRefFindsOrGivesANullReference()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        table.Add(1, 10).Try();
        ref int found = ref table.GetValueRefOrNullRef(1);
        Assert.False(Unsafe.IsNullRef(ref found)).Try();
        found = 11;
        Assert.Equal(11, table[1]).Try();
        ref int missing = ref table.GetValueRefOrNullRef(2);
        Assert.True(Unsafe.IsNullRef(ref missing)).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result TryGetValueAndGetValueOrDefault()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        table.Add(1, 10).Try();
        Assert.True(table.TryGetValue(1, out int value)).Try();
        Assert.Equal(10, value).Try();
        Assert.False(table.TryGetValue(2, out value)).Try();
        Assert.Equal(0, value).Try();
        Assert.Equal(10, table.GetValueOrDefault(1)).Try();
        Assert.Equal(0, table.GetValueOrDefault(2)).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result AddWithinCapacityNeverAllocates()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        Assert.Error(CollectionError.CapacityExceeded, table.AddWithinCapacity(1, 1)).Try();
        int capacity = Assert.Ok(table.EnsureCapacity(3)).Try();
        Assert.True(capacity >= 3).Try();
        for (int i = 0; i < capacity; i++)
        {
            Assert.False(table.AddWithinCapacity(i, i).IsError).Try();
        }

        Assert.Error(CollectionError.DuplicateKey, table.AddWithinCapacity(0, 0)).Try();
        Assert.Error(CollectionError.CapacityExceeded, table.AddWithinCapacity(capacity, 0)).Try();
        Assert.Equal(capacity, table.Count()).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result EnsureCapacityReportsOutOfMemoryAndKeepsTheEntries()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        table.Add(1, 10).Try();
        backing.FailAfter = backing.Allocations;
        Assert.Error(AllocError.OutOfMemory, table.EnsureCapacity(1000)).Try();
        Assert.Equal(10, table[1]).Try();
        table.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result ManyEntriesSurviveGrowthAndRemoval()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        for (int i = 0; i < 100; i++)
        {
            Assert.True(table.TryAdd(i, i * i)).Try();
        }

        for (int i = 0; i < 100; i += 2)
        {
            Assert.True(table.Remove(i)).Try();
        }

        Assert.Equal(50, table.Count()).Try();
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(i % 2 == 1, table.ContainsKey(i)).Try();
        }

        for (int i = 1; i < 100; i += 2)
        {
            Assert.Equal(i * i, table[i]).Try();
        }

        for (int i = 0; i < 100; i += 2)
        {
            Assert.True(table.TryAdd(i, -i)).Try();
        }

        Assert.Equal(100, table.Count()).Try();
        table.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result RemoveGivesTheRemovedValue()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        table.Add(1, 10).Try();
        Assert.True(table.Remove(1, out int removed)).Try();
        Assert.Equal(10, removed).Try();
        Assert.False(table.Remove(1, out removed)).Try();
        Assert.Equal(0, removed).Try();
        Assert.False(table.Remove(2)).Try();
        Assert.Equal(0, table.Count()).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result ClearRemovesEntriesAndKeepsTheTableUsable()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        for (int i = 0; i < 10; i++)
        {
            table.Add(i, i).Try();
        }

        table.Clear();
        Assert.Equal(0, table.Count()).Try();
        Assert.False(table.ContainsKey(3)).Try();
        Assert.True(table.TryAdd(3, 30)).Try();
        Assert.Equal(30, table[3]).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result EnumerationFollowsInsertionOrder()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        table.Add(30, 3).Try();
        table.Add(10, 1).Try();
        table.Add(20, 2).Try();
        table.Remove(10);
        int keys = 0;
        int values = 0;
        foreach (var pair in table)
        {
            keys = keys * 100 + pair.Key;
            values = values * 10 + pair.Value;
        }

        Assert.Equal(3020, keys).Try();
        Assert.Equal(32, values).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result ACustomComparerDecidesKeyEquality()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, ModuloComparer>(Interface<IAllocator>.Of(ref backing), new ModuloComparer { Modulus = 10 });
        Assert.True(table.TryAdd(3, 1)).Try();
        Assert.False(table.TryAdd(13, 2)).Try();
        Assert.True(table.ContainsKey(23)).Try();
        Assert.Equal(1, table[43]).Try();
        Assert.True(table.Remove(33)).Try();
        Assert.Equal(0, table.Count()).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result StringKeysCompareByTheirBytes()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<string, int, EqualityComparer<string>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<string>.Default);
        table.Add("ann", 1).Try();
        table.Add("bob", 2).Try();
        Assert.Equal(1, table["ann"]).Try();
        Assert.Error(CollectionError.DuplicateKey, table.Add("bob", 3)).Try();
        table.Dispose();
        return default;
    }

    [Test]
    static Result DisposeGivesAllMemoryBack()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var table = new Dictionary<int, int, EqualityComparer<int>>(Interface<IAllocator>.Of(ref backing), EqualityComparer<int>.Default);
        for (int i = 0; i < 50; i++)
        {
            table.Add(i, i).Try();
        }

        table.Dispose();
        return Assert.Equal(0, backing.Live);
    }
}
