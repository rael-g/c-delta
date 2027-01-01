using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Probe;

sealed class Square(int side, bool described) : ShapeBase
{
    public override int Area() => side * side;

    public override int Resize(int factor)
    {
        GC.Collect();
        return factor > 0 ? side * side * factor : throw new StatusException(StatusError.Bad);
    }

    public override int Describe(string label) => described ? label.Length : 0;
}

sealed class PlainSquare(int side) : ShapeBase
{
    public override int Area() => side * side;

    public override int Resize(int factor) => side * side * factor;
}

sealed class Refusing : ShapeBase
{
    public override int Area() => 0;

    public override int Resize(int factor) => throw new StatusException(StatusError.Gone);
}

sealed class Tinter : TinterBase
{
    public override int Tint(ReadOnlySpan<Color> colors) => colors.Length == 2 && colors[0] == Color.Green && colors[1] == Color.Blue ? 1 : 0;
}

sealed class Broken : ShapeBase
{
    public override int Area() => 0;

    public override int Resize(int factor) => throw new InvalidOperationException("broken");
}

sealed class Shelf : VaultBase
{
    public readonly Vec[] Data = GC.AllocateArray<Vec>(2, pinned: true);

    public override ref Vec At(int index) => ref Data[index];

    public override ref readonly Vec First() => ref Data[0];

    public override int Weigh(Vec? vec) => vec.HasValue ? (int)vec.Value.Y : 4;

    public override unsafe void Poke(ref byte data) => Unsafe.As<byte, int>(ref data) = 4;

    public override unsafe int Peek(in byte data) => Unsafe.As<byte, int>(ref Unsafe.AsRef(in data));

    private readonly int[] _marks = GC.AllocateArray<int>(2, pinned: true);

    public override ReadOnlySpan<int> Ids()
    {
        _marks[0] = 4;
        _marks[1] = 7;
        return _marks;
    }

    public override Span<Vec> Cells(int count) => Data.AsSpan(0, count);
}

sealed class Till : LenderBase
{
    public readonly Vec[] Data = GC.AllocateArray<Vec>(1, pinned: true);

    public override unsafe void Lend(out byte* data) => data = (byte*)Unsafe.AsPointer(ref Data[0]);

    public override unsafe void Borrow(int id, out byte* data) => Lend(out data);
}

sealed class Wall : GalleryBase
{
    public override int Sum(ReadOnlySpan<IVault> vaults)
    {
        int total = 0;
        foreach (IVault vault in vaults)
        {
            total += (int)vault.First().X;
        }

        return total + vaults.Length;
    }

    public int Out;
    public readonly int[] Marks = GC.AllocateArray<int>(2, pinned: true);
    public readonly Vec[] Cell = GC.AllocateArray<Vec>(1, pinned: true);

    public override unsafe Badge Take()
    {
        Out++;
        return new Badge { Handle = (Raw.pr_badge*)Unsafe.AsPointer(ref Marks[0]) };
    }

    public override unsafe void Drop(Badge badge)
    {
        if (badge.Handle == (Raw.pr_badge*)Unsafe.AsPointer(ref Marks[0]))
        {
            Out--;
        }
    }

    public override ReadOnlySpan<int> Ids() => Marks;

    public override ref Vec First() => ref Cell[0];

    public override unsafe void Lend(out byte* data) => data = (byte*)Unsafe.AsPointer(ref Marks[1]);
}

sealed class Grower : GrowerBase
{
    public override void Fill(out Grown @out)
    {
        @out = default;
        @out.First = 5;
        @out.Second = 6;
    }

    public override void Nest(out Nest @out)
    {
        @out = default;
        @out.Inner.First = 5;
        @out.Inner.Second = 6;
        @out.Pair[0] = @out.Inner;
        @out.Pair[1] = @out.Inner;
        @out.Tail = 3;
    }

    public override void Hold(out Hold @out)
    {
        @out = default;
        @out.Inner.First = 5;
        @out.Inner.Second = 6;
        @out.Tail = 3;
    }

    public override Grown Make()
    {
        Grown grown = default;
        grown.First = 5;
        grown.Second = 6;
        return grown;
    }

    public override Hold Held()
    {
        Hold held = default;
        held.Inner = Make();
        held.Tail = 3;
        return held;
    }

    public override Grown Query(int fail)
    {
        if (fail != 0)
        {
            throw new StatusException(StatusError.Bad);
        }

        Grown grown = default;
        grown.First = 5;
        grown.Second = 6;
        return grown;
    }
}

sealed class Foreign : IShape
{
    public int Area() => 0;

    public int Resize(int factor) => factor;
}

sealed class Sum : SinkBase
{
    public int Total;

    public override void Put(int value, bool urgent) => Total += urgent ? 2 * value : value;
}

sealed class FlushingSum : SinkBase
{
    public int Total;

    public override void Put(int value, bool urgent) => Total += value;

    public override int Flush() => Total + 1;
}

sealed class Reader : SourceBase
{
    private int position;

    public override int Read() => ++position;

    public override int Rewind()
    {
        position = 0;
        return 1;
    }
}

sealed class Tally : LoggerBase
{
    public int Total;

    public override void Write(int value) => Total += value;
}

static unsafe class Program
{
    private const int Success = 42;
    private const int LongText = 300;
    private const int ManyNames = 20;

    static int Constants() =>
        Api.Limit == 64 && Api.Mask == 4294967295u && Api.IoFail == -1 && Api.IsEven(4) && !Api.IsEven(3)
            && Api.Mix(Color.Red, Color.Red) == Color.Red && Api.Mix(Color.Red, Color.Green) == Color.Blue
            && Api.Allows(Access.Read | Access.Write, Access.Write) && !Api.Allows(Access.Read, Access.Write)
            ? 0 : 1;

    static StatusError? Failure(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (StatusException exception)
        {
            return exception.Error;
        }
    }

    static bool Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (T)
        {
            return true;
        }
    }

    static int Owners()
    {
        Box box = Api.BoxOpen(5);
        Box other = Api.BoxOpen(3);
        if (box.BoxValue() != 5 || box.BoxSum(other) != 8 || box.BoxSum(null) != 5 || Api.BoxLive() != 2)
        {
            return 3;
        }

        other.BoxTake();
        box.Close();
        bool closed = box.Handle == null;
        box.Close();
        if (!closed || Api.BoxLive() != 0)
        {
            return 4;
        }

        Box empty = Api.BoxOpen(0);
        if (Failure(() => empty.Close()) != StatusError.Gone)
        {
            return 5;
        }

        if (Failure(() => Api.BoxOpen(-1)) != StatusError.Bad || Api.BoxLive() != 0)
        {
            return 6;
        }

        using Counter counter = Api.CounterNew(10);
        if (counter.CounterNext() != 10 || counter.CounterNext() != 11)
        {
            return 7;
        }

        Name? found = Api.NameFind(7);
        if (!found.HasValue || found.Value.NameText() != "seven" || Api.NameFind(1).HasValue)
        {
            return 8;
        }

        found.Value.Dispose();
        Raw.pr_ref held = Api.RefMake(9);
        if (Api.RefLive() != 9)
        {
            return 9;
        }

        held.Dispose();
        return Api.RefLive() == 0 ? 0 : 10;
    }

    static int Texts()
    {
        if (Api.Greeting() != "hi" || Api.Missing(false) != null || Api.Missing(true) != "here")
        {
            return 11;
        }

        string longText = new('a', LongText);
        if (Api.TextLength("four") != 4 || Api.TextLength(null) != 0 || Api.TextLength("\u00e9") != 2
            || Api.TextLength(longText) != LongText || Api.TextBytes("ab") != 'a' + 'b'
            || Api.TextBytes(longText) != LongText * 'a')
        {
            return 12;
        }

        byte[] storage = new byte[8];
        nuint used = Api.JoinNames(["ab", "cd"], storage);
        string[] many = Enumerable.Repeat(new string('x', ManyNames), ManyNames).ToArray();
        byte[] room = new byte[1024];
        nuint joined = Api.JoinNames(many, room);
        return used == 4 && storage[0] == 'a' && storage[3] == 'd'
            && joined == ManyNames * ManyNames && room[(int)joined - 1] == 'x' ? 0 : 13;
    }

    static int Sequences()
    {
        float[] from = [1.0f, 2.0f];
        float[] to = new float[2];
        Api.Scale(from, to, 3.0f);
        if (to[0] != 3.0f || to[1] != 6.0f)
        {
            return 14;
        }

        Span<byte> produced = Api.Fill(new byte[8]);
        if (produced.Length != 3 || produced[2] != 3)
        {
            return 15;
        }

        Span<int> split = Api.Split([0, 1, 2, 3, 4], new int[5]);
        int bumped = 4;
        Api.Bump(ref bumped);
        Api.Divide(17, 5, out int quotient, out int remainder);
        return split.Length == 3 && split[2] == 4 && bumped == 5 && quotient == 3 && remainder == 2
            ? 0 : 16;
    }

    static int Statuses()
    {
        Status more = Api.Step(0, out int first);
        Status ok = Api.Step(1, out int second);
        if (more != Status.More || first != 1 || ok != Status.Ok || second != 2
            || Failure(() => Api.Step(-1, out _)) != StatusError.Bad)
        {
            return 17;
        }

        try
        {
            Api.Io(2);
            return 18;
        }
        catch (ProbeStatusException exception) when (exception.Error == ProbeStatusError.IoFail
            && exception.Message == "IoFail")
        {
        }

        if (Api.Io(1) != ProbeStatus.IoAgain)
        {
            return 18;
        }

        Api.Check(1);
        return Failure(() => Api.Check(-1)) == StatusError.Gone ? 0 : 19;
    }

    static int Callbacks()
    {
        int visited = 0;
        int count = Api.Each(10, value =>
        {
            visited += value;
            GC.Collect();
            return value < 3;
        });
        if (count != 4 || visited != 6)
        {
            return 20;
        }

        string said = "";
        Api.Say(message => said = message);
        string told = "";
        string heard = "";
        ITeller teller = Api.TellerNative();
        teller.Tell(message => told = message);
        teller.Hear(word => heard = word);
        if (told != "told" || heard != "heard")
        {
            return 46;
        }

        int listed = 0;
        Api.List(names => listed = names.Length + names[2]!.Length);
        float length = 0.0f;
        Api.VisitVec((ref Vec vec) => length = vec.X + vec.Y);
        if (said != "hello" || listed != 6 || length != 7.0f)
        {
            return 21;
        }

        int calls = 0;
        bool rethrown = Throws<InvalidOperationException>(() => Api.Each(10, _ =>
        {
            calls++;
            throw new InvalidOperationException("stop");
        }));
        return rethrown && calls == 1 && Api.Each(1, _ => true) == 1 ? 0 : 44;
    }

    static int Structs()
    {
        Api.ItemFill(out Item item);
        if (item.Color != Color.Blue || item.Access != Access.All || !item.Enabled
            || item.Values.Length != 2 || item.Values[1] != 20 || item.Slots[3] != 4
            || item.Name != "filled" || item.Note != null)
        {
            return 22;
        }

        int* values = stackalloc int[1];
        values[0] = 100;
        Item changed = item;
        changed.Values = new ReadOnlySpan<int>(values, 1);
        changed.Enabled = false;
        if (Api.ItemTotal(in item) != 2 * 40 || Api.ItemTotal(in changed) != -2 * 110
            || Api.ItemLabel(in item) != "filled")
        {
            return 23;
        }

        Vec vec = new() { X = 1.0f, Y = 2.0f };
        Raw.pr_desc desc = new() { size = 12 };
        if (Api.VecLength(in vec) != 3.0f || Api.DescSize(in desc) != 12)
        {
            return 24;
        }

        int weighed = 0x01020304;
        if (Api.Weigh(in weighed) != 10 || Api.Weigh(in weighed, 1) != 4)
        {
            return 25;
        }

        ref int cell = ref Api.Slot<int>(1);
        cell = 8;
        if (Api.Slot<int>(1) != 8 || !Unsafe.IsNullRef(ref Api.Slot<int>(9)))
        {
            return 26;
        }

        Raw.pr_bits bits = new() { low = -3, high = 5 };
        if (Api.Default(2) != 6 || Api.Default(2, 5) != 10 || Api.Square(5) != 25
            || bits.low != -3 || bits.high != 5 || Api.BitsLow(in bits) != -3)
        {
            return 27;
        }

        Api.StreamOpen(out Stream stream);
        return stream.Advance(5) == 15 && stream.Position == 15 ? 0 : 28;
    }

    static int Enumerations()
    {
        if (Api.ColorsCount() != 3)
        {
            return 29;
        }

        Color[] colors = new Color[2];
        if (Api.Colors(colors).Length != 2 || colors[1] != Color.Green)
        {
            return 30;
        }

        Color[] painted = new Color[2];
        Api.Paint(colors, painted);
        fixed (Color* pinned = painted)
        {
            Palette palette = default;
            palette.Colors = new ReadOnlySpan<Color>(pinned, 2);
            if (painted[1] != Color.Blue || palette.Colors[1] != Color.Blue || Api.PaletteSum(in palette) != 3)
            {
                return 39;
            }
        }

        using Tinter tinter = new Tinter();
        if (Api.TintDrive(tinter) != 1)
        {
            return 39;
        }

        Span<int> listed = Api.PrimesList(new int[8]);
        return Api.PrimesListCount() == 4 && listed.Length == 4 && listed[3] == 7 ? 0 : 31;
    }

    static int Sizes()
    {
        Sheet sheet = default;
        sheet.One.Value = 5;
        Sized one = default;
        one.Value = 5;
        if (Api.SheetSum(in sheet) != 32893 || Api.SizedValue(one) != 805 || Api.SizedOr(one) != 805 || Api.SizedOr(null) != -1)
        {
            return 70;
        }

        using Grower grower = new();
        if (Api.GrowerDrive(grower) != 0)
        {
            return 75;
        }

        if (Api.MakeDrive(grower) != 0)
        {
            return 80;
        }

        if (Api.GrownTake(() =>
        {
            Grown grown = default;
            grown.First = 5;
            grown.Second = 6;
            return grown;
        }) != 0)
        {
            return 81;
        }

        if (Api.NestDrive(grower) != 0)
        {
            return 79;
        }

        if (Api.GrownVisit((out Grown grown) =>
        {
            grown = default;
            grown.First = 5;
            grown.Second = 6;
        }) != 5)
        {
            return 77;
        }

        if (!Throws<InvalidOperationException>(() => Api.GrownVisit((out Grown grown) => throw new InvalidOperationException())) || Api.GrownVisited() != 0)
        {
            return 78;
        }

        Api.SizedWrite(out Sized written);
        Sized given = Api.SizedGiven();
        return written.Value == 2 && given.Value == 1 ? 0 : 71;
    }

    static int Refs()
    {
        ReadOnlyRowRefs rows = Api.RowList();
        ref readonly Row second = ref rows[1];
        Api.RowFill(out ReadOnlyRowRefs filled);
        if (rows.Length() != 3 || second.Key != 20 || Api.RowNone().Length() != 0 || Api.RowFirst(2)[0].Key != 10 || filled.Length() != 2 || filled[1].Key != 20)
        {
            return 72;
        }

        if (Api.RowQuery(0)[2].Key != 30 || !Throws<StatusException>(() => Api.RowQuery(1)) || !Throws<IndexOutOfRangeException>(() => _ = Api.RowList()[3].Key))
        {
            return 73;
        }

        RowRefs open = Api.RowWritable();
        open[1].Key = 8;
        if (open.Length() != 2 || Api.RowWritable()[1].Key != 8)
        {
            return 76;
        }

        PegRefs pegs = Api.PegList();
        pegs[0].Key = 7;
        return pegs.Length() == 2 && Api.PegList()[0].Key == 7 ? 0 : 74;
    }

    static int Views()
    {
        ref Vec origin = ref Api.VecOrigin();
        origin.X = 5.0f;
        ref readonly Vec unit = ref Api.VecUnit();
        if (Api.VecOrigin().X != 5.0f || unit.Y != 1.0f || !Unsafe.IsNullRef(ref Api.VecFind(9)) || Api.VecFind(1).X != 3.0f)
        {
            return 60;
        }

        IVault native = Api.VaultNative();
        if (native.First().X != 1.0f || Api.VaultDrive(native) != 8 || native.At(1).Y != 7.0f)
        {
            return 61;
        }

        Api.VaultName(out string name);
        IDepot depot = Api.DepotNative();
        depot.Label(out string label);
        if (name != "vault" || Api.VaultTitle(1) != "title" || Api.VaultTitle(0) != null || Failure(() => Api.VaultTitle(-1)) != StatusError.Bad || label != "depot")
        {
            return 64;
        }

        Vec given = new() { X = 4.0f, Y = 5.0f };
        if (Api.VecSum(given) != 9 || Api.VecSum(null) != -1 || native.Weigh(given) != 9 || native.Weigh(null) != -1 || Api.VaultWeigh(native) != 499)
        {
            return 63;
        }

        Api.VaultLend(out Vec* lent);
        Api.VaultBorrow(0, out Vec* kept);
        ILender lender = Api.LenderNative();
        lender.Lend(out byte* offered);
        lender.Borrow(0, out byte* borrowed);
        if (lent[1].X != 3.0f || kept != lent || offered != (byte*)lent || borrowed != (byte*)lent || Failure(() => lender.Borrow(-1, out _)) != StatusError.Bad || Api.LenderRead(lender) != 102)
        {
            return 66;
        }

        using Till till = new Till();
        till.Data[0].X = 2.0f;
        if (Api.LenderRead(till) != 200)
        {
            return 67;
        }

        IVault[] several = [native, native, native];
        IVault[] many = new IVault[40];
        Array.Fill(many, native);
        IGallery gallery = Api.GalleryNative();
        using Wall wall = new Wall();
        if (Api.VaultSum(several) != 3 || Api.VaultSum(many) != 40 || Api.VaultSum(default) != 0 || gallery.Sum(many) != 40 || Api.GalleryDrive(gallery) != 200 || Api.GalleryDrive(wall) != 400)
        {
            return 68;
        }

        Ticket item = depot.Take();
        Coin coin = depot.Mint();
        if (Api.DepotLent() != 2)
        {
            return 69;
        }

        item.Dispose();
        item.Dispose();
        coin.Close();
        if (Api.DepotLent() != 0)
        {
            return 70;
        }

        int cell = 0;
        native.Poke(ref *(byte*)&cell);
        if (cell != 9 || native.Peek(in *(byte*)&cell) != 9 || Api.VaultTouch(native) != 909)
        {
            return 71;
        }

        wall.Marks[0] = 4;
        wall.Marks[1] = 7;
        wall.Cell[0].X = 6.0f;
        Badge badge = wall.Take();
        badge.Source = wall;
        if (wall.Out != 1)
        {
            return 72;
        }

        badge.Dispose();
        Badge own = gallery.Take();
        if (wall.Out != 0 || Api.BadgesOut() != 1)
        {
            return 73;
        }

        own.Dispose();
        if (Api.BadgesOut() != 0 || Api.GalleryUse(gallery) != 1014 || Api.GalleryUse(wall) != 1167 || wall.Out != 0)
        {
            return 74;
        }

        depot.Melt(depot.Mint());
        if (Api.DepotLent() != 0)
        {
            return 75;
        }

        ReadOnlySpan<int> listed = Api.VaultMarks();
        ReadOnlySpan<int> ids = native.Ids();
        if (listed.Length != 3 || listed[2] != 5 || Api.VaultBlob().Length != 0 || Api.VaultRow(0).Length != 0 || Api.VaultRow(2)[1].X != 3.0f || ids.Length != 3 || native.Cells(2)[0].X != 1.0f || Api.VaultTotal(native) != 1003)
        {
            return 65;
        }

        using Shelf shelf = new Shelf();
        shelf.Data[0].X = 10.0f;
        return Api.VaultDrive(shelf) == 17 && shelf.Data[1].Y == 7.0f && Api.VaultWeigh(shelf) == 304 && Api.VaultTotal(shelf) == 1100 && Api.VaultTouch(shelf) == 404 ? 0 : 62;
    }

    static int Tables()
    {
        IShape native = Api.ShapeNative();
        if (native.Area() != 6 || native.Resize(3) != 18
            || Failure(() => native.Resize(0)) != StatusError.Bad
            || native.Describe("ab") != 2 || Api.ShapeDrive(native) != 600 + 5000)
        {
            return 32;
        }

        using Square square = new(2, true);
        using PlainSquare plain = new(3);
        using Refusing refusing = new();
        using Broken broken = new();
        if (Api.ShapeDrive(square) != 400 + 5000 || Api.ShapeDrive(plain) != 900
            || Api.ShapeDrive(refusing) != -1
            || !Throws<InvalidOperationException>(() => Api.ShapeDrive(broken))
            || !Throws<ArgumentException>(() => Api.ShapeDrive(new Foreign())))
        {
            return 33;
        }

        Raw.pr_shape* table = ShapeBridge.RawTable(broken);
        int area = 0;
        CdCalls.Enter();
        Raw.pr_status status = table->resize(table, 1, &area);
        CdCalls.Leave();
        if (status != Raw.pr_status.PR_BAD || !Throws<InvalidOperationException>(CdCalls.Rethrow))
        {
            return 45;
        }

        Api.HolderMake(out Holder holder);
        Holder reshaped = holder;
        reshaped.Shape = square;
        if (holder.Tag != 6 || holder.Shape.Area() != 6 || reshaped.Shape.Area() != 4)
        {
            return 34;
        }

        ISink sinkNative = SinkBridge.FromRaw(Raw.pr_sink_native(), Raw.pr_sink_native_context());
        sinkNative.Put(3, true);
        if (Api.SinkNativeSum() != 6 || sinkNative.Flush() != 6)
        {
            return 35;
        }

        using Sum sum = new();
        using FlushingSum flushing = new();
        if (Api.SinkRun(sum, 4) != -1 || sum.Total != 10 || Api.SinkRun(flushing, 4) != 7)
        {
            return 36;
        }

        ISource sourceNative = Api.SourceOpen();
        if (sourceNative.Read() != 1 || sourceNative.Rewind() != 1)
        {
            return 37;
        }

        using Reader reader = new();
        if (Api.SourceDrain(reader) != 1 + 2 + 100 + 1000)
        {
            return 38;
        }

        ILogger logger = Api.LoggerNative();
        logger.Write(1);
        using Tally tally = new();
        if (Api.LoggerDrive(logger) != 70 || Api.LoggerNativeSum() != 7
            || Api.LoggerDrive(tally) != -1 || tally.Total != 6)
        {
            return 39;
        }

        int total = 0;
        int finished = 0;
        Handler* handlers = stackalloc Handler[1];
        handlers[0] = default;
        handlers[0].On = &Heard;
        Group group = default;
        group.Boot = () => 5;
        Group wired = group;
        wired.Handlers = new ReadOnlySpan<Handler>(handlers, 1);
        int booted = Api.GroupEmit(in wired, 10);
        group.Dispose();
        if (booted != 5 || s_heard != 10)
        {
            throw new InvalidOperationException("group");
        }

        Node node = default;
        node.Update = (ref NodeCtx state, int dt) =>
        {
            state.Tick += dt;
            total += dt;
            return total;
        };
        node.Finish = () => finished++;
        NodeCtx ctx = default;
        int run = Api.NodeRun(in node, ref ctx);
        node.Dispose();
        return run == 3 && ctx.Tick == 3 && finished == 1 ? 0 : 40;
    }

    static int s_heard;

    [System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Heard(nint user, int value) => s_heard += value;

    static int Registry()
    {
        IShape shape = Api.RegistryGet<IShape>("shape")!;
        ISource source = Api.RegistryGet<ISource>("source")!;
        if (shape.Area() != 6 || source.Read() != 1 || Api.RegistryGet<IShape>("none") != null)
        {
            return 44;
        }

        using Square square = new(4, true);
        Api.RegistryPut<IShape>("mine", square);
        if (Api.RegistryGet<IShape>("mine")!.Area() != 16)
        {
            return 45;
        }

        if (Api.RegistryFind<IShape>("shape").Area() != 6)
        {
            return 46;
        }

        try
        {
            Api.RegistryFind<IShape>("none");
            return 47;
        }
        catch (StatusException error) when (error.Error == StatusError.Gone)
        {
        }

        try
        {
            Api.RegistryGet<string>("shape");
            return 48;
        }
        catch (ArgumentException)
        {
            return 0;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Subscribe(Hub hub, int[] total)
    {
        Hook hook = value => total[0] += value;
        hub.HubOn(hook);
        return new WeakReference(hook);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Watch(int factor)
    {
        Watch watch = value => value * factor;
        Api.WatchSet(1, watch);
        return new WeakReference(watch);
    }

    static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    static int Kept()
    {
        int[] total = new int[1];
        Hub hub = Api.HubNew();
        WeakReference hook = Subscribe(hub, total);
        Collect();
        hub.HubEmit(3);
        hub.HubEmit(4);
        if (total[0] != 7 || !hook.IsAlive)
        {
            return 49;
        }

        hub.Dispose();
        Collect();
        if (hook.IsAlive)
        {
            return 50;
        }

        WeakReference watch = Watch(6);
        Collect();
        if (Api.WatchFire(1, 7) != 42 || !watch.IsAlive)
        {
            return 51;
        }

        Api.WatchClear(1);
        Collect();
        return Api.WatchFire(1, 7) == -1 && !watch.IsAlive ? 0 : 52;
    }

    const int StressRounds = 500;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Submit(int job, List<JobState> states)
    {
        Done done = state => states.Add(state);
        Api.Submit(job, done);
        return new WeakReference(done);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference SubmitPooled(IPool pool, int job, List<JobState> states)
    {
        Done done = state => states.Add(state);
        pool.Submit(job, done);
        return new WeakReference(done);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Refused(List<JobState> states)
    {
        Done done = state => states.Add(state);
        try
        {
            Api.Submit(-1, done);
        }
        catch (StatusException exception) when (exception.Error == StatusError.Bad)
        {
            return new WeakReference(done);
        }

        throw new InvalidOperationException("the refused job was accepted");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference RefusedPooled(IPool pool, List<JobState> states)
    {
        Done done = state => states.Add(state);
        try
        {
            pool.Submit(-1, done);
        }
        catch (StatusException exception) when (exception.Error == StatusError.Bad)
        {
            return new WeakReference(done);
        }

        throw new InvalidOperationException("the refused job was accepted");
    }

    sealed class Counts
    {
        public int Items;
        public int Finished;
        public int Late;
    }

    static Action<int> Counting(Counts counts, ManualResetEventSlim gate) => item =>
    {
        gate.Wait();
        if (Volatile.Read(ref counts.Finished) != 0)
        {
            Interlocked.Increment(ref counts.Late);
        }

        Interlocked.Increment(ref counts.Items);
    };

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (WeakReference Body, WeakReference Done) ForEach(int count, Counts counts, ManualResetEventSlim gate)
    {
        Body body = new(Counting(counts, gate));
        Done done = state => Interlocked.Increment(ref counts.Finished);
        Api.ForEach(count, body, done);
        return (new WeakReference(body), new WeakReference(done));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (WeakReference Body, WeakReference Done) ForEachPooled(IPool pool, int count, Counts counts, ManualResetEventSlim gate)
    {
        Body body = new(Counting(counts, gate));
        Done done = state => Interlocked.Increment(ref counts.Finished);
        pool.ForEach(count, body, done);
        return (new WeakReference(body), new WeakReference(done));
    }

    static int Once()
    {
        List<JobState> states = new();
        WeakReference now = Submit(0, states);
        Collect();
        if (now.IsAlive || states.Count != 1 || states[0] != JobState.Done)
        {
            return 60;
        }

        List<JobState> later = new();
        List<JobState> cancelled = new();
        WeakReference pending = Submit(1, later);
        WeakReference dropped = Submit(3, cancelled);
        Collect();
        if (!pending.IsAlive || !dropped.IsAlive || later.Count != 0 || cancelled.Count != 0)
        {
            return 61;
        }

        Api.JobCancel(3);
        Api.JobsRun();
        Api.JobsRun();
        Collect();
        if (pending.IsAlive || dropped.IsAlive || later.Count != 1 || cancelled.Count != 1 || cancelled[0] != JobState.Cancelled)
        {
            return 62;
        }

        List<JobState> none = new();
        IPool pool = Api.PoolNative();
        WeakReference refused = Refused(none);
        WeakReference refusedPooled = RefusedPooled(pool, none);
        WeakReference pooled = SubmitPooled(pool, 2, none);
        Collect();
        if (refused.IsAlive || refusedPooled.IsAlive || pooled.IsAlive || none.Count != 1)
        {
            return 63;
        }

        foreach (bool pooledBatch in new[] { false, true })
        {
            Counts counts = new();
            using ManualResetEventSlim gate = new();
            (WeakReference body, WeakReference done) = pooledBatch ? ForEachPooled(pool, 100, counts, gate) : ForEach(100, counts, gate);
            Collect();
            bool held = body.IsAlive && done.IsAlive;
            gate.Set();
            Api.JobsWait();
            Collect();
            if (!held || body.IsAlive || done.IsAlive || counts.Items != 100 || counts.Finished != 1 || counts.Late != 0)
            {
                return 64;
            }
        }

        List<JobState> repeated = new();
        for (int i = 0; i < StressRounds; i++)
        {
            Submit(0, repeated);
        }

        return repeated.Count == StressRounds ? 0 : 65;
    }

    static int Namespaces()
    {
        Vec vec = new() { X = 3.0f, Y = 4.0f };
        RawExtra.ex_pair pair = new();
        pair.first.x = 1.0f;
        pair.second.x = 2.0f;
        RawExtra.ex_swap(&pair);
        return Extra.Api.Norm(in vec) == 25.0f && pair.first.x == 2.0f ? 0 : 41;
    }

    static int Shim()
    {
        ReadOnlySpan<int> primes = Raw.pr_primes;
        return primes.Length == 4 && primes[2] == 5 && (nint)Raw.PR_NO_DATA == -1 ? 0 : 43;
    }

    static int Main()
    {
        Func<int>[] checks =
        [
            Constants, Owners, Texts, Sequences, Statuses, Callbacks, Structs, Enumerations, Tables, Registry, Kept,
            Once,
            Views, Sizes, Refs, Namespaces, Shim,
        ];
        foreach (Func<int> check in checks)
        {
            int failed = check();
            if (failed != 0)
            {
                return failed;
            }
        }

        return Success;
    }
}
