using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Forms;

sealed unsafe class Shelf : StoreBase
{
    public readonly int* Cells = (int*)NativeMemory.AllocZeroed(2 * sizeof(int));

    public override ref byte At(int index) => ref *(byte*)(Cells + index);

    public override ref byte Peek(int index) => ref *(byte*)(Cells + index);
}

sealed class Fixed(int start) : TabBase
{
    public override int Value(int add) => start + add;
}

sealed class MyPlaces : PlacesBase
{
    public override int Take(ReadOnlySpan<nint> items) => (int)(items[0] * 10 + items[1]);
}

sealed unsafe class MyQueue : QueueBase
{
    public CmdRef Held;

    public override CmdRef Current() => Held;

    public override int Submit(ReadOnlySpan<CmdRef> cmds) => cmds.Length * 100 + (cmds[1].Handle == Held.Handle ? 1 : 0);
}

sealed class MyMinter : MinterBase
{
    public override void Mint(int id, out Cmd first, out Cmd second)
    {
        first = Api.CmdNew(id);
        second = default;
        if (id == -1)
        {
            throw new StatusException(StatusError.Bad);
        }

        second = Api.CmdNew(id + 1);
        if (id == -2)
        {
            throw new InvalidOperationException("thrown");
        }
    }

    public override Cmd Take(int id) => Api.CmdNew(id);
}

sealed class MyHook : HookBase
{
    public override void Flag(out int flag) => flag = 7;
}

sealed unsafe class Sinks : SinkBase
{
    public int Calls;
    private readonly int* _cell = (int*)NativeMemory.AllocZeroed(sizeof(int));
    private readonly Fixed _first = new(40);
    private readonly Fixed _second = new(70);

    private static void Check(int seed)
    {
        if (seed == -2)
        {
            throw new InvalidOperationException("thrown");
        }

        if (seed < 0)
        {
            throw new StatusException(StatusError.Bad);
        }
    }

    public override int Make(int seed)
    {
        Check(seed);
        return seed * 2;
    }

    public override void Split(int seed, out int low, out int high)
    {
        low = seed;
        high = seed + 1;
        Check(seed);
    }

    public override void Note(out int seen)
    {
        Calls++;
        seen = 1;
    }

    public override int Count() => Calls + 6;

    public override void Tabs(int seed, out ITab first, out ITab second)
    {
        first = _first;
        second = _second;
        Check(seed);
    }

    public override void Map(int seed, out byte* data)
    {
        *_cell = seed;
        data = (byte*)_cell;
        Check(seed);
    }

    public override void Look(out byte* data)
    {
        *_cell = 4;
        data = (byte*)_cell;
    }

    public override Pair Pair(int seed)
    {
        Check(seed);
        return new Pair { Left = seed, Right = seed + 1 };
    }
}

sealed unsafe class MyAlpha : AlphaBase
{
    public readonly Raw.fm_pix* Pix = (Raw.fm_pix*)NativeMemory.AllocZeroed((nuint)sizeof(Raw.fm_pix));
    public int Drops;

    public override AlphaPix Take() => new() { Handle = Pix };

    public override void Drop(AlphaPix pix) => Drops += pix.Handle == Pix ? 1 : 100;
}

sealed unsafe class MyBeta : BetaBase
{
    public readonly Raw.fm_pix* Pix = (Raw.fm_pix*)NativeMemory.AllocZeroed((nuint)sizeof(Raw.fm_pix));
    public int Drops;

    public override BetaPix Take() => new() { Handle = Pix };

    public override void Drop(BetaPix pix) => Drops += pix.Handle == Pix ? 1 : 100;
}

sealed class KeyProbe
{
    public int Seen;
    public Key Held;

    public void Invoke(Key key) => Seen = key.KeyId();

    public Status Invoke(out Key outKey)
    {
        outKey = Held;
        return Status.Ok;
    }
}

sealed unsafe class MyRing : RingBase
{
    public Raw.fm_key* Held;

    public override Key Open() => new() { Handle = Held };

    public override bool Done(Key key) => key.Handle == Held;

    public override Key Peek() => new() { Handle = Held };
}

sealed class MyStepper : StepperBase
{
    public override Probe Step(int key) => key switch
    {
        0 => Forms.Probe.Hit,
        1 => Forms.Probe.Miss,
        _ => throw new ProbeException(ProbeError.Bad),
    };
}

sealed unsafe class MyPool : PoolBase
{
    public override void Both(out Vec* first, out Vec* second) => Api.VecBoth(out first, out second);

    public override int Count(out Vec* found) => Api.VecCount(out found);

    public override Probe Probe(int key, out Vec* found) => Api.VecProbe(key, out found);
}

sealed unsafe class MyFinder : FinderBase
{
    public override void Find(int key, out Vec* found) => Api.VecFind(key, out found);

    public override void Maybe(int key, out Vec* found) => Api.VecSeek(key, out found);
}

sealed class MyKeys : KeysetBase
{
    public override int Sum(ReadOnlySpan<Key> keys) => keys.Length * 100 + keys[0].KeyId() * 10 + keys[1].KeyId();
}

sealed class MyLens : LensBase
{
    public override int Read(in Pair pair) => pair.Left * 10 + pair.Right;
}

static unsafe class Program
{
    private const int Success = 42;

    static int Main()
    {
        int failed = Tables();
        if (failed == 0)
        {
            failed = Views();
        }

        if (failed == 0)
        {
            failed = Scopes();
        }

        if (failed == 0)
        {
            failed = Slots();
        }

        if (failed == 0)
        {
            failed = Typed();
        }

        if (failed == 0)
        {
            failed = Implemented();
        }

        if (failed == 0)
        {
            failed = Owners();
        }

        if (failed == 0)
        {
            failed = Handles();
        }

        if (failed == 0)
        {
            failed = Sequences();
        }

        if (failed == 0)
        {
            failed = ConstStructs();
        }

        if (failed == 0)
        {
            failed = Handed();
        }

        if (failed == 0)
        {
            failed = Fields();
        }

        if (failed == 0)
        {
            failed = Links();
        }

        if (failed == 0)
        {
            failed = Addresses();
        }

        if (failed == 0)
        {
            failed = Lent();
        }

        if (failed == 0)
        {
            failed = Kept();
        }

        if (failed == 0)
        {
            failed = Failed();
        }

        if (failed == 0)
        {
            failed = Gathered();
        }

        if (failed == 0)
        {
            failed = Named();
        }

        if (failed == 0)
        {
            failed = Visited();
        }

        if (failed == 0)
        {
            failed = Given();
        }

        if (failed == 0)
        {
            failed = Offered();
        }

        if (failed == 0)
        {
            failed = Minted();
        }

        if (failed == 0)
        {
            failed = Unasked();
        }

        return failed == 0 ? Success : failed;
    }

    static int Links()
    {
        Api.LinksFill(out Links filled);
        if (filled.First().Left != 1 || filled.Second().Right != 4 || !Unsafe.IsNullRef(in filled.Maybe()) || filled.Payload<int>() != 5)
        {
            return 110;
        }

        string?[] files = filled.Files();
        if (filled.Window != 7 || filled.Cols()[1] != 2 || files.Length != 2 || files[1] != "cde" || Api.LinksSum(in filled) != 5375041)
        {
            return 111;
        }

        Pair first = new Pair { Left = 2 };
        Pair second = new Pair { Right = 3 };
        Pair maybe = new Pair { Left = 1 };
        int payload = 4;
        nint* cols = stackalloc nint[1];
        cols[0] = 3;
        byte* text = stackalloc byte[3] { (byte)'x', (byte)'y', 0 };
        byte** written = &text;
        Links links = default;
        links = links.WithFirst(ref first).WithSecond(ref second).WithMaybe(ref maybe).WithPayload(ref payload);
        links = links.WithCols(new Span<nint>(cols, 1));
        links.Window = 6;
        ref global::Raw.fm_links raw = ref Unsafe.As<Links, global::Raw.fm_links>(ref links);
        raw.files = written;
        raw.file_count = 1;
        return Api.LinksSum(in links) == 2364132 ? 0 : 112;
    }

    static int Addresses()
    {
        Span<nint> items = stackalloc nint[2] { 4, 2 };
        ReadOnlySpan<nint> list = Api.Addresses();
        if (Api.AddressesSum(items) != 42 || list.Length != 2 || list[1] != 2)
        {
            return 113;
        }

        nint seen = 0;
        Api.AddressesEach(each => seen = each[0] * 10 + each[1]);
        using var places = new MyPlaces();
        return seen == 12 && Api.PlacesDrive(places) == 12 ? 0 : 114;
    }

    static int Lent()
    {
        using Cmd owned = Api.CmdNew(4);
        Span<CmdRef> cmds = stackalloc CmdRef[2];
        cmds[0] = new CmdRef { Handle = owned.Handle };
        cmds[1] = Api.CmdMain();
        Batch batch = default;
        batch.Head = Api.CmdMain();
        fixed (CmdRef* pinned = cmds)
        {
            batch = batch.WithItems(new ReadOnlySpan<CmdRef>(pinned, 2));
            if (Api.CmdSum(cmds) != 49 || Api.BatchSum(in batch) != 949 || batch.Items()[0].Handle != owned.Handle)
            {
                return 118;
            }
        }

        int seen = 0;
        CmdRef main = cmds[1];
        Api.CmdEach(cmd => seen = cmd.Handle == main.Handle ? 1 : 0);
        IQueue queue = Api.QueueNew();
        using var mine = new MyQueue { Held = main };
        if (seen != 1 || queue.Current().Handle != main.Handle)
        {
            return 119;
        }

        return Api.QueueDrive(mine) == 201 ? 0 : 120;
    }

    static int SumTabs(ReadOnlySpan<ITab> tabs)
    {
        int sum = tabs.Length * 1000;
        for (int i = 0; i < tabs.Length; i++)
        {
            sum += tabs[i].Value(i);
        }

        return sum;
    }

    static int Gathered() => Api.TabsEach(SumTabs) == 2111 && Api.FeederNew().Tabs(SumTabs) == 2111 ? 0 : 130;

    static int SumNames(string?[] names)
    {
        int sum = names.Length * 1000;
        foreach (string? name in names)
        {
            sum += name?.Length ?? 100;
        }

        return sum;
    }

    static int Named() => Api.NamesEach(SumNames) == 3105 && Api.LabelsEach(SumNames) == 2005 ? 0 : 131;

    static int Visit(ITab tab, int add) => tab.Value(add);

    static int Visited()
    {
        int seen = 0;
        int sum = Api.TabVisit<ITab>((tab, add) =>
        {
            seen = add;
            return tab.Value(add);
        });
        if (sum != 75 || seen != 5 || Api.TabVisit<ITab>(Visit) != 75)
        {
            return 132;
        }

        try
        {
            Api.TabVisit<ITab>((_, _) => throw new InvalidOperationException("thrown"));
            return 133;
        }
        catch (InvalidOperationException)
        {
            return 0;
        }
    }

    static Status Give(out Cmd cmd)
    {
        cmd = Api.CmdNew(7);
        return Status.Ok;
    }

    static Status Abandon(out Cmd cmd)
    {
        cmd = Api.CmdNew(8);
        return Status.Bad;
    }

    static int Given()
    {
        int ended = Api.CmdEnded();
        if (Api.CmdTake(Give) != 7 || Api.CmdEnded() != ended + 1 || Api.FeederNew().Take(Give) != 7 || Api.CmdEnded() != ended + 2)
        {
            return 134;
        }

        if (Api.CmdTake(Abandon) != -1 || Api.CmdEnded() != ended + 3)
        {
            return 135;
        }

        try
        {
            Api.CmdTake((out Cmd cmd) =>
            {
                cmd = Api.CmdNew(9);
                throw new InvalidOperationException("thrown");
            });
            return 136;
        }
        catch (InvalidOperationException)
        {
            return Api.CmdEnded() == ended + 4 ? 0 : 137;
        }
    }

    static int Offered()
    {
        int ended = Api.CmdEnded();
        if (Api.CmdOffer(Give) != 0 || Api.CmdEnded() != ended + 1)
        {
            return 138;
        }

        return Api.CmdOffer(Abandon) == 1 && Api.CmdEnded() == ended + 2 ? 0 : 139;
    }

    static int Minted()
    {
        using var minter = new MyMinter();
        int ended = Api.CmdEnded();
        if (Api.MinterDrive(minter, 3) != 34 || Api.CmdEnded() != ended + 2)
        {
            return 140;
        }

        if (Api.MinterDrive(minter, -1) != -1 || Api.CmdEnded() != ended + 3)
        {
            return 141;
        }

        try
        {
            Api.MinterDrive(minter, -2);
            return 142;
        }
        catch (InvalidOperationException)
        {
            return Api.CmdEnded() == ended + 5 ? 0 : 143;
        }
    }

    static int Unasked()
    {
        using var minter = new MyMinter();
        int ended = Api.CmdEnded();
        return Api.MinterUnasked(minter, 3) == 3 && Api.CmdEnded() == ended + 3 ? 0 : 144;
    }

    static int Kept()
    {
        IKeeper keeper = Api.KeeperNew();
        WeakReference refused = Refused(keeper);
        (WeakReference accepted, KeptCallback kept, int[] total) = Accepted(keeper);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        keeper.Fire();
        if (refused.IsAlive || !accepted.IsAlive || total[0] != 7)
        {
            return 121;
        }

        KeptCallback same = kept;
        kept.Dispose();
        (WeakReference next, KeptCallback nextKept, int[] _) = Accepted(keeper);
        same.Dispose();
        kept.Dispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        if (!next.IsAlive)
        {
            return 129;
        }

        nextKept.Dispose();
        nextKept.Dispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        keeper.Maybe(_ => { }, out KeptCallback absent);
        absent.Dispose();
        absent.Dispose();
        PassDesc pass = default;
        using Recorder recorder = new();
        PassDesc recorded = pass.WithUser(recorder);
        return accepted.IsAlive ? 122 : Api.PassRun(pass) != 5 ? 123 : Api.PassRun(recorded) == 11 ? 0 : 130;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Refused(IKeeper keeper)
    {
        int[] total = new int[1];
        KeeperKeepFn listener = bytes => total[0] += bytes[0];
        try
        {
            keeper.Keep(listener, 0, out _);
        }
        catch (StatusException)
        {
            return new WeakReference(listener);
        }

        throw new InvalidOperationException("kept");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static (WeakReference, KeptCallback, int[]) Accepted(IKeeper keeper)
    {
        int[] total = new int[1];
        KeeperKeepFn listener = bytes => total[0] += bytes[0];
        keeper.Keep(listener, 1, out KeptCallback kept);
        return (new WeakReference(listener), kept, total);
    }

    static int Failed()
    {
        bool ok = Api.Ask((out bool runs, out int total, out Mood mood, out Pair pair) =>
        {
            Fill(out runs, out total, out mood, out pair);
            return Status.Bad;
        }) == -1;
        ok &= Api.Left(-1) == 1;
        ok &= Thrown(() => Api.Ask((out bool runs, out int total, out Mood mood, out Pair pair) => throw new InvalidOperationException("early")));
        ok &= Api.Left(-1) == 1;
        ok &= Thrown(() => Api.Ask((out bool runs, out int total, out Mood mood, out Pair pair) =>
        {
            Fill(out runs, out total, out mood, out pair);
            throw new InvalidOperationException("late");
        }));
        ok &= Api.Left(-1) == 1;
        Api.Watch(2, (out bool runs, out int total, out Mood mood, out Pair pair) => throw new InvalidOperationException("kept"));
        ok &= Thrown(() => Api.Poke(2));
        ok &= Api.Left(-1) == 1;
        Api.Unwatch(2);
        IHost host = Api.HostNew();
        ok &= Thrown(() => host.Query((out bool runs, out int total, out Mood mood, out Pair pair) => throw new InvalidOperationException("slot")));
        ok &= Api.Left(-1) == 1;
        ok &= Api.Mint((out Key minted) =>
        {
            minted = Api.KeyMain();
            return Status.Bad;
        }) == -1;
        ok &= Api.Left(-1) == 1;
        ok &= Thrown(() => Api.Mint((out Key minted) => throw new InvalidOperationException("mint")));
        ok &= Api.Left(-1) == 1;
        ok &= Thrown(() => Api.Maybe((out int value) => throw new InvalidOperationException("early")));
        ok &= Api.Left(0) == 1;
        ok &= Thrown(() => Api.Maybe((out int value) =>
        {
            value = 8;
            throw new InvalidOperationException("late");
        }));
        ok &= Api.Left(0) == 1;
        return ok ? 0 : 140;
    }

    static void Fill(out bool runs, out int total, out Mood mood, out Pair pair)
    {
        runs = true;
        total = 2;
        mood = Mood.Wild;
        pair = new Pair { Left = 1, Right = 3 };
    }

    static bool Thrown(Action call)
    {
        try
        {
            call();
        }
        catch (InvalidOperationException)
        {
            return true;
        }

        return false;
    }

    static int Fields()
    {
        using var mine = new MyHook();
        Hook hook = default;
        hook = hook.WithUser(mine);
        if (Api.HookRun(in hook) != 7)
        {
            return 100;
        }

        Api.GridFill(out Grid filled);
        if (filled.Moods[0] != Mood.Wild || filled.Moods[1] != Mood.Calm || filled.Pairs[1].Right != 4 || filled.Keys[1].KeyId() != 6)
        {
            return 101;
        }

        Grid built = default;
        built.Moods[1] = Mood.Wild;
        built.Pairs[0].Left = 2;
        built.Pairs[1].Right = 3;
        built.Keys[0] = Api.KeyMain();
        built.Keys[1] = filled.Keys[1];
        if (Api.GridSum(in built) != 1241)
        {
            return 102;
        }

        return Notes() != 0 ? 131 : Palettes();
    }

    static unsafe int Notes()
    {
        Api.NoteMake(out var held);
        Note note = new() { Handle = held.@ref };
        ReadOnlySpan<Note> notes = [note, note];
        if (Api.NotesSum(notes) != 14)
        {
            return 1;
        }

        using MyBinder binder = new();
        if (Api.BinderDrive(binder) != 72)
        {
            return 2;
        }

        held.Dispose();
        return Api.NoteDropped() == 7 ? 0 : 3;
    }

    static unsafe int Palettes()
    {
        Api.PaletteFill(out Palette filled);
        if (filled.Moods().Length != 3 || filled.Moods()[2] != Mood.Wild || filled.Pairs().Length != 2 || filled.Pairs()[1].Left != 3)
        {
            return 124;
        }

        filled.Pairs()[1].Left = 7;
        if (Api.PaletteSum(in filled) != 3228)
        {
            return 125;
        }

        Mood* moods = stackalloc Mood[2];
        moods[0] = Mood.Calm;
        moods[1] = Mood.Wild;
        Pair* pairs = stackalloc Pair[3];
        pairs[0] = default;
        pairs[1] = default;
        pairs[2] = default;
        pairs[2].Left = 5;
        Palette empty = default;
        Palette built = empty.WithMoods(new ReadOnlySpan<Mood>(moods, 2)).WithPairs(new ReadOnlySpan<Pair>(pairs, 3));
        if (empty.Moods().Length != 0 || built.Moods().Length != 2 || Api.PaletteSum(in built) != 2315)
        {
            return 126;
        }

        return 0;
    }

    static int Tables()
    {
        int seen = 0;
        Api.GiveTable(tab => seen = tab.Value(2));
        if (seen != 42)
        {
            return 1;
        }

        int picked = Api.Pick((ITab first, ITab second, out ITab chosen) => chosen = second);
        return picked == 71 ? 0 : 2;
    }

    static int Views()
    {
        int calls = 0;
        int total = 0;
        Api.GiveBytes(bytes =>
        {
            calls++;
            total += bytes.Length + (bytes.Length > 0 ? bytes[0] : 0);
        });
        if (calls != 2 || total != 100)
        {
            return 10;
        }

        int filled = Api.FillFloats(samples =>
        {
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] *= 2.0f;
            }
        });
        if (filled != 12)
        {
            return 11;
        }

        int pairs = 0;
        Api.GivePairs(items =>
        {
            foreach (Pair item in items)
            {
                pairs += item.Left * item.Right;
            }
        });
        if (pairs != 14)
        {
            return 12;
        }

        if (Api.Ask(Answer) != 1213)
        {
            return 13;
        }

        int writes = 0;
        int kept = Api.Maybe((out int value) =>
        {
            writes++;
            value = 8;
        });
        if (kept != 8 || writes != 2)
        {
            return 14;
        }

        int typed = Api.Typed((ref byte value, in byte input) => Unsafe.As<byte, int>(ref value) += Unsafe.As<byte, int>(ref Unsafe.AsRef(in input)));
        if (typed != 7)
        {
            return 15;
        }

        Pair both = new Pair { Left = 2, Right = 5 };
        return Api.PairSum(in both) == 7 ? 0 : 16;
    }

    static Status Answer(out bool runs, out int total, out Mood mood, out Pair pair)
    {
        runs = true;
        total = 2;
        mood = Mood.Wild;
        pair = new Pair { Left = 1, Right = 3 };
        return Status.Ok;
    }

    static int Scopes()
    {
        int steps = 0;
        int done = 0;
        Api.Once(bytes => steps += bytes.Length, samples => done += (int)samples[1]);
        if (steps != 3 || done != 5)
        {
            return 20;
        }

        int heard = 0;
        using (Dev dev = Api.DevOpen())
        {
            dev.DevListen(bytes =>
            {
                foreach (byte one in bytes)
                {
                    heard += one;
                }
            });
            GC.Collect();
            dev.DevEmit();
        }

        if (heard != 'x' + 'y' + 'z')
        {
            return 21;
        }

        Api.Watch(1, Answer);
        GC.Collect();
        int poked = Api.Poke(1);
        Api.Unwatch(1);
        return poked == 1213 && Api.Poke(1) == -2 ? 0 : 22;
    }

    static int Slots()
    {
        IHost host = Api.HostNew();
        int fed = 0;
        host.Feed(bytes => fed += bytes.Length);
        if (fed != 3)
        {
            return 30;
        }

        host.Query(Answer);
        int later = 0;
        host.Later(bytes => later += bytes[0] + bytes[1]);
        return later == 'd' + 'e' ? 0 : 32;
    }

    static int Typed()
    {
        using var shelf = new Shelf();
        shelf.Cells[0] = 3;
        shelf.Cells[1] = 4;
        if (Api.StoreDrive(shelf) != 1043 || shelf.Cells[1] != 104)
        {
            return 40;
        }

        IStore native = Api.StoreNew();
        Unsafe.As<byte, int>(ref native.At(0)) += 8;
        return Unsafe.As<byte, int>(ref native.Peek(0)) == 9 ? 0 : 41;
    }

    static int Implemented()
    {
        using var sinks = new Sinks();
        int failed = Api.SinkDrive(sinks);
        if (failed != 0 || sinks.Calls != 2)
        {
            return failed != 0 ? failed : 50;
        }

        try
        {
            Api.SinkThrows(sinks);
            return 51;
        }
        catch (InvalidOperationException exception) when (exception.Message == "thrown")
        {
        }

        return Api.SinkThrown() == 1 ? 0 : 52;
    }

    static int Owners()
    {
        IAlpha alpha = Api.AlphaNew();
        IBeta beta = Api.BetaNew();
        AlphaPix first = alpha.Take();
        BetaPix second = beta.Take();
        Pix third = Api.PixNew();
        if (first.Handle->w != 10 || second.Handle->w != 20 || third.PixWidth() != 30)
        {
            return 60;
        }

        first.Dispose();
        second.Close();
        third.Dispose();
        if (Api.Dropped() != 111 || first.Handle != null || second.Handle != null || third.Handle != null)
        {
            return 62;
        }

        using var mine = new MyAlpha();
        using var other = new MyBeta();
        mine.Pix->w = 7;
        other.Pix->w = 7;
        if (Api.AlphaDrive(mine) != 7 || mine.Drops != 1)
        {
            return 63;
        }

        return Api.BetaDrive(other) == 7 && other.Drops == 1 ? 0 : 64;
    }

    static int Handles()
    {
        Key main = Api.KeyMain();
        Api.KeyGet(out Key other);
        if (main.KeyId() != 5 || other.KeyId() != 6 || main.KeyPair(other) != 56 || main.KeyPair(null) != 50)
        {
            return 70;
        }

        var probe = new KeyProbe { Held = other };
        Api.Keys(probe.Invoke);
        if (probe.Seen != 6 || Api.Mint(probe.Invoke) != 6)
        {
            return 71;
        }

        if (main.EntryOf().Key.Handle != main.Handle)
        {
            return 72;
        }

        IRing ring = Api.RingNew();
        Key opened = ring.Open();
        if (!ring.Done(opened) || ring.Peek().KeyId() != 6)
        {
            return 73;
        }

        using var mine = new MyRing { Held = main.Handle };
        return Api.RingDrive(mine) == 55 ? 0 : 74;
    }

    static int Handed()
    {
        Api.VecFind(1, out Vec* found);
        if (found->X != 3)
        {
            return 100;
        }

        found->X = 30;
        if (Api.VecTotal() != 37)
        {
            return 101;
        }

        found->X = 3;
        Vec* kept = found;
        try
        {
            Api.VecFind(7, out kept);
            return 102;
        }
        catch (StatusException)
        {
        }

        if (kept != null)
        {
            return 102;
        }

        Api.VecSeek(9, out Vec* none);
        Api.VecSeek(1, out Vec* seen);
        if (none != null || seen->Y != 4)
        {
            return 103;
        }

        try
        {
            Api.VecLost(out _);
            return 104;
        }
        catch (InvalidOperationException)
        {
        }

        Api.VecFirst(out Vec* first);
        if (first->Y != 2)
        {
            return 105;
        }

        IFinder finder = Api.FinderNew();
        finder.Find(1, out Vec* called);
        finder.Maybe(5, out Vec* absent);
        if (called->X != 3 || absent != null)
        {
            return 106;
        }

        using var mine = new MyFinder();
        if (Api.FinderDrive(mine) != 0)
        {
            return 107;
        }

        int located = Api.VecLocate((out Vec* slot) =>
        {
            Api.VecFirst(out slot);
            return Status.Ok;
        });
        int refused = Api.VecLocate((out Vec* slot) =>
        {
            Api.VecFirst(out slot);
            return Status.Bad;
        });
        return located == 1 && refused == 0 ? Placed() : 108;
    }

    static int Placed()
    {
        Api.VecBoth(out Vec* left, out Vec* right);
        if (left->X != 1 || right->X != 3)
        {
            return 110;
        }

        if (Api.VecCount(out Vec* counted) != 2 || counted->X != 3)
        {
            return 111;
        }

        if (Api.VecProbe(0, out Vec* probed) != Probe.Hit || probed->X != 1)
        {
            return 112;
        }

        if (Api.VecProbe(1, out probed) != Probe.Miss || probed != null)
        {
            return 113;
        }

        try
        {
            Api.VecProbe(2, out probed);
            return 113;
        }
        catch (ProbeException)
        {
        }

        IPool pool = Api.PoolNew();
        pool.Both(out left, out right);
        pool.Probe(0, out probed);
        if (right->X != 3 || pool.Count(out counted) != 2 || counted->X != 3 || probed->X != 1)
        {
            return 114;
        }

        using var mine = new MyPool();
        if (Api.PoolDrive(mine) != 0)
        {
            return 115;
        }

        int gathered = Api.VecGather((out Vec* first, out Vec* second) =>
        {
            Api.VecFirst(out first);
            Api.VecFirst(out second);
            return Status.Ok;
        });
        int failed = Api.VecGather((out Vec* first, out Vec* second) =>
        {
            Api.VecFirst(out first);
            Api.VecFirst(out second);
            return Status.Bad;
        });
        int tallied = Api.VecTally((out Vec* found) => Api.VecCount(out found));
        int scouted = Api.VecScout((out Vec* found) =>
        {
            Api.VecFirst(out found);
            return Probe.Miss;
        });
        return gathered == 11 && failed == 0 && tallied == 23 && scouted == 11 ? 0 : 116;
    }

    static int Sequences()
    {
        Span<Key> keys = stackalloc Key[2];
        keys[0] = Api.KeyMain();
        Api.KeyGet(out keys[1]);
        if (Api.CountKeys(keys) != 56)
        {
            return 80;
        }

        ReadOnlySpan<Key> list = Api.KeyList();
        if (list.Length != 2 || list[1].KeyId() != 6)
        {
            return 81;
        }

        Group group = default;
        fixed (Key* pinned = keys)
        {
            group = group.WithItems(new ReadOnlySpan<Key>(pinned, 2));
            if (Api.GroupSum(group) != 56 || group.Items()[0].KeyId() != 5)
            {
                return 82;
            }
        }

        int seen = 0;
        Api.KeysEach(each => seen = each.Length * 100 + each[0].KeyId() * 10 + each[1].KeyId());
        if (seen != 256)
        {
            return 83;
        }

        using var mine = new MyKeys();
        return Api.KeysetDrive(mine) == 256 ? 0 : 84;
    }

    static int ConstStructs()
    {
        using var lens = new MyLens();
        if (Api.LensDrive(lens) != 34)
        {
            return 90;
        }

        using var stepper = new MyStepper();
        return Api.StepperDrive(stepper) == 12 ? 0 : 91;
    }
}

sealed class Recorder : PassDescBase
{
    public override int Record(int arg1) => arg1 + 10;
}

sealed unsafe class MyBinder : BinderBase
{
    public override int Bind(ReadOnlySpan<Note> notes) => notes.Length * 30 + 5 + *(int*)notes[0].Handle->handle;
}
