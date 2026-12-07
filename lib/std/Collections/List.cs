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

static unsafe class ListTests
{
    private const int Room = 32768;

    [Test]
    static Result NewListIsEmpty()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        Assert.Equal(0, list.Count()).Try();
        Assert.Equal(0, list.Capacity()).Try();
        Assert.Equal(0, list.AsSpan().Length).Try();
        list.Dispose();
        return Assert.Equal(0, backing.Allocations);
    }

    [Test]
    static Result AddAppendsAndGrowsByDoubling()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(10);
        Assert.Equal(4, list.Capacity()).Try();
        for (int i = 1; i < 5; i++)
        {
            list.Add(10 + i);
        }

        Assert.Equal(5, list.Count()).Try();
        Assert.Equal(8, list.Capacity()).Try();
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(10 + i, list[i]).Try();
        }

        list.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result IndexerGivesAReference()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(1);
        list[0] = 5;
        list[0] += 2;
        Assert.Equal(7, list[0]).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result AddRangeAppendsAllItems()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([1, 2, 3]);
        list.AddRange([4, 5, 6, 7, 8, 9]);
        list.AddRange(default(ReadOnlySpan<int>));
        Assert.True(Mem.Eql<int>(list.AsSpan(), [1, 2, 3, 4, 5, 6, 7, 8, 9])).Try();
        list.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result AddRangeFitsInExistingCapacity()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.EnsureCapacity(10).Try();
        int before = backing.Allocations;
        list.AddRange([1, 2, 3]);
        Assert.Equal(before, backing.Allocations).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result InsertMovesTheItemsAfterIt()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Insert(0, 2);
        list.Insert(0, 1);
        list.Insert(2, 4);
        list.Insert(2, 3);
        Assert.True(Mem.Eql<int>(list.AsSpan(), [1, 2, 3, 4])).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result AddWithinCapacityNeverAllocates()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        Assert.Error(CollectionError.CapacityExceeded, list.AddWithinCapacity(1)).Try();
        Assert.Equal(4, Assert.Ok(list.EnsureCapacity(4)).Try()).Try();
        for (int i = 0; i < 4; i++)
        {
            Assert.Ok(list.AddWithinCapacity(i)).Try();
        }

        Assert.Error(CollectionError.CapacityExceeded, list.AddWithinCapacity(4)).Try();
        Assert.Equal(4, list.Count()).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result EnsureCapacityKeepsItemsAndReturnsTheCapacityReached()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(1);
        list.Add(2);
        int reached = Assert.Ok(list.EnsureCapacity(100)).Try();
        Assert.True(reached >= 100).Try();
        Assert.Equal(reached, list.Capacity()).Try();
        Assert.Equal(reached, Assert.Ok(list.EnsureCapacity(10)).Try()).Try();
        Assert.True(Mem.Eql<int>(list.AsSpan(), [1, 2])).Try();
        list.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result EnsureCapacityReportsOutOfMemoryAndKeepsTheList()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(1);
        backing.FailAfter = backing.Allocations;
        Assert.Error(AllocError.OutOfMemory, list.EnsureCapacity(1000)).Try();
        Assert.Equal(1, list.Count()).Try();
        Assert.Equal(1, list[0]).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result TrimExcessShrinksTheCapacityToTheCount()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([1, 2, 3]);
        list.EnsureCapacity(50).Try();
        list.TrimExcess();
        Assert.Equal(3, list.Capacity()).Try();
        Assert.True(Mem.Eql<int>(list.AsSpan(), [1, 2, 3])).Try();
        list.Clear();
        list.TrimExcess();
        Assert.Equal(0, list.Capacity()).Try();
        list.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result TrimExcessKeepsTheMemoryWhenTheAllocatorRefuses()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([1, 2, 3]);
        int capacity = list.Capacity();
        backing.FailAfter = backing.Allocations;
        list.TrimExcess();
        Assert.Equal(capacity, list.Capacity()).Try();
        Assert.True(Mem.Eql<int>(list.AsSpan(), [1, 2, 3])).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result ContainsAndIndexOfUseTheStdEquality()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<string>(Interface<IAllocator>.Of(ref backing));
        list.Add("a");
        list.Add("b");
        list.Add("a");
        Assert.True(list.Contains("b")).Try();
        Assert.False(list.Contains("c")).Try();
        Assert.Equal(0, list.IndexOf("a")).Try();
        Assert.Equal(1, list.IndexOf("b")).Try();
        Assert.Equal(-1, list.IndexOf("c")).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result RemoveTakesOutTheFirstMatch()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([1, 2, 1, 3]);
        Assert.True(list.Remove(1)).Try();
        Assert.False(list.Remove(9)).Try();
        Assert.True(Mem.Eql<int>(list.AsSpan(), [2, 1, 3])).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result RemoveAtAndRemoveRangeCloseTheGap()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([0, 1, 2, 3, 4, 5, 6]);
        list.RemoveAt(0);
        list.RemoveRange(1, 2);
        list.RemoveRange(2, 0);
        list.RemoveAt(list.Count() - 1);
        Assert.True(Mem.Eql<int>(list.AsSpan(), [1, 4, 5])).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result ClearKeepsTheCapacity()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([1, 2, 3, 4, 5]);
        int capacity = list.Capacity();
        list.Clear();
        Assert.Equal(0, list.Count()).Try();
        Assert.Equal(capacity, list.Capacity()).Try();
        list.Dispose();
        return default;
    }

    [Test]
    static Result ForeachVisitsItemsInOrder()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([1, 2, 3]);
        int sum = 0;
        int order = 0;
        foreach (int item in list)
        {
            sum += item;
            order = order * 10 + item;
        }

        Assert.Equal(6, sum).Try();
        Assert.Equal(123, order).Try();
        var empty = new List<int>(Interface<IAllocator>.Of(ref backing));
        foreach (int item in empty)
        {
            return Assert.True(false);
        }

        list.Dispose();
        return default;
    }

    [Test]
    static Result DisposeGivesTheMemoryBackAndLeavesAnEmptyList()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.AddRange([1, 2, 3]);
        list.Dispose();
        Assert.Equal(0, backing.Live).Try();
        Assert.Equal(0, list.Count()).Try();
        return Assert.Equal(0, list.Capacity());
    }

    [Test]
    static Result ListsOfStructsKeepTheirFields()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<KeyValuePair<int, long>>(Interface<IAllocator>.Of(ref backing));
        for (int i = 0; i < 20; i++)
        {
            list.Add(new KeyValuePair<int, long> { Key = i, Value = i * 1000L });
        }

        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(i, list[i].Key).Try();
            Assert.Equal(i * 1000L, list[i].Value).Try();
        }

        list.Dispose();
        return default;
    }

    [Test(Panics = "index out of bounds")]
    static void IndexerPanicsOutOfRange()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(1);
        _ = list[1];
    }

    [Test(Panics = "index out of bounds")]
    static void InsertPanicsPastTheCount()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(1);
        list.Insert(2, 5);
    }

    [Test(Panics = "index out of bounds")]
    static void InsertPanicsBeforeTheStart()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Insert(-1, 5);
    }

    [Test(Panics = "out of memory")]
    static void AddPanicsWhenMemoryRunsOut()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        backing.FailAfter = 0;
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(1);
    }

    [Test]
    static Result AddWithinCapacityFillsTheReservedRoom()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        Assert.Ok(list.EnsureCapacity(3)).Try();
        for (int i = 0; i < list.Capacity(); i++)
        {
            Assert.Ok(list.AddWithinCapacity(i)).Try();
        }

        Assert.Error(CollectionError.CapacityExceeded, list.AddWithinCapacity(9)).Try();
        list.Dispose();
        return default;
    }

    [Test(Panics = "collection modified during enumeration")]
    static void AddingWhileEnumeratingPanics()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var list = new List<int>(Interface<IAllocator>.Of(ref backing));
        list.Add(1);
        list.Add(2);
        foreach (int item in list)
        {
            list.Add(item);
        }
    }
}
