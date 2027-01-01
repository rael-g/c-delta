const std = @import("std");
const forms = @import("forms.zig");

const expect = std.testing.expect;
const expectEqual = std.testing.expectEqual;

test "every declaration compiles" {
    std.testing.refAllDecls(forms);
    std.testing.refAllDecls(forms.Tab);
    std.testing.refAllDecls(forms.Host);
    std.testing.refAllDecls(forms.Dev);
}

const State = struct {
    calls: i32 = 0,
    total: i32 = 0,
    done: i32 = 0,
};

fn onTable(state: *State, tab: forms.Tab) void {
    state.total = tab.value(2);
}

fn onPick(_: *State, _: forms.Tab, second: forms.Tab, chosen: *forms.Tab) void {
    chosen.* = second;
}

fn onBytes(state: *State, bytes: []const u8) void {
    state.calls += 1;
    state.total += @intCast(bytes.len);
    if (bytes.len > 0) state.total += bytes[0];
}

fn onFloats(_: *State, samples: []f32) void {
    for (samples) |*sample| sample.* *= 2.0;
}

fn onPairs(state: *State, pairs: []const forms.Pair) void {
    for (pairs) |pair| state.total += pair.left * pair.right;
}

fn onOut(state: *State, runs: *bool, total: *i32, mood: *forms.Mood, pair: *forms.Pair) forms.Status {
    state.calls += 1;
    runs.* = true;
    total.* = 2;
    mood.* = .wild;
    pair.* = .{ .left = 1, .right = 3 };
    return .ok;
}

fn sumNames(_: *State, names: []const ?[*:0]const u8) i32 {
    var sum: i32 = @intCast(names.len * 1000);
    for (names) |name| sum += if (name) |text| @intCast(std.mem.len(text)) else 100;
    return sum;
}

fn give(_: *State, cmd: *forms.Cmd) forms.Status {
    cmd.* = forms.cmdNew(7);
    return .ok;
}

fn abandon(_: *State, cmd: *forms.Cmd) forms.Status {
    cmd.* = forms.cmdNew(8);
    return .bad;
}

fn keep(_: *State, _: *forms.Cmd) forms.Status {
    return .bad;
}

fn visit(state: *State, tab: forms.Tab, add: i32) i32 {
    state.total = add;
    return tab.value(add);
}

fn peek(state: *State, tab: ?forms.Tab) i32 {
    if (tab) |given| return given.value(1);
    state.calls += 1;
    return 0;
}

const MyMinter = extern struct {
    table: forms.raw.fm_minter,

    pub fn mint(_: *MyMinter, id: i32, first: *forms.Cmd, second: *forms.Cmd) forms.StatusError!void {
        first.* = forms.cmdNew(id);
        if (id < 0) return forms.StatusError.Bad;
        second.* = forms.cmdNew(id + 1);
    }

    pub fn take(_: *MyMinter, id: i32) forms.StatusError!forms.Cmd {
        return forms.cmdNew(id);
    }
};

fn onMaybe(state: *State, value: *i32) void {
    state.calls += 1;
    value.* = 8;
}

fn onTyped(_: *State, value: *u8, input: *const u8) void {
    const into: *i32 = @ptrCast(@alignCast(value));
    const from: *const i32 = @ptrCast(@alignCast(input));
    into.* += from.*;
}

fn onStep(state: *State, bytes: []const u8) void {
    state.total += @intCast(bytes.len);
}

fn onDone(state: *State, samples: []f32) void {
    state.done += @intFromFloat(samples[1]);
}

test "tables of a callback" {
    var state = State{};
    forms.giveTable(&state, onTable);
    try expectEqual(42, state.total);
    try expectEqual(71, forms.pick(&state, onPick));
}

test "views and outputs of a callback" {
    var bytes = State{};
    forms.giveBytes(&bytes, onBytes);
    try expect(bytes.calls == 2 and bytes.total == 100);
    var state = State{};
    try expectEqual(12, forms.fillFloats(&state, onFloats));
    forms.givePairs(&state, onPairs);
    try expectEqual(14, state.total);
    try expectEqual(1213, forms.ask(&state, onOut));
    var maybe = State{};
    try expectEqual(8, forms.maybe(&maybe, onMaybe));
    try expectEqual(2, maybe.calls);
    try expectEqual(7, forms.typed(&state, onTyped));
}

test "scopes" {
    var job = State{};
    forms.once(&job, onStep, onDone);
    try expect(job.total == 3 and job.done == 5);

    var listener = State{};
    var dev = forms.devOpen();
    defer dev.deinit();
    dev.devListen(&listener, onBytes);
    dev.devEmit();
    try expectEqual(3 + 'x', listener.total);

    var watcher = State{};
    forms.watch(1, &watcher, onOut);
    try expectEqual(1213, forms.poke(1));
    forms.unwatch(1);
    try expectEqual(-2, forms.poke(1));
}

fn seqOf(context: anytype, comptime called: fn (@TypeOf(context), []const u8) void) forms.CbSeq {
    const Raw = struct {
        fn call(user: ?*anyopaque, bytes: ?*const anyopaque, size: usize) callconv(.c) void {
            const data: []const u8 = if (bytes) |pointer| @as([*]const u8, @ptrCast(pointer))[0..size] else &.{};
            called(@ptrCast(@alignCast(user.?)), data);
        }
    };
    return .{ .context = @ptrCast(context), .function = @ptrCast(&Raw.call) };
}

fn outOf(state: *State, comptime called: fn (*State, *bool, *i32, *forms.Mood, *forms.Pair) forms.Status) forms.CbOut {
    const Raw = struct {
        fn call(user: ?*anyopaque, runs: *bool, total: *i32, mood: *forms.Mood, pair: *forms.Pair) callconv(.c) forms.raw.fm_status {
            return @intCast(@intFromEnum(called(@ptrCast(@alignCast(user.?)), runs, total, mood, pair)));
        }
    };
    return .{ .context = @ptrCast(state), .function = @ptrCast(&Raw.call) };
}

fn tableOf(state: *State) forms.CbTable {
    const Raw = struct {
        fn call(user: ?*anyopaque, tab: *forms.raw.fm_tab) callconv(.c) void {
            onTable(@ptrCast(@alignCast(user.?)), .{ .ptr = @ptrCast(tab), .vtable = tab });
        }
    };
    return .{ .context = @ptrCast(state), .function = @ptrCast(&Raw.call) };
}

test "slots that take callbacks" {
    const host = forms.hostNew();
    var fed = State{};
    host.feed(seqOf(&fed, onBytes));
    try expectEqual(100, fed.total);
    var asked = State{};
    try host.query(outOf(&asked, onOut));
    var later = State{};
    host.later(seqOf(&later, onStep));
    try expectEqual(2, later.total);
    var seen = State{};
    host.listen(tableOf(&seen));
    host.fire();
    try expectEqual(72, seen.total);
}

const Shelf = extern struct {
    table: forms.raw.fm_store,
    cells: [2]i32,

    pub fn at(self: *Shelf, index: i32) *u8 {
        return @ptrCast(&self.cells[@intCast(index)]);
    }

    pub fn peek(self: *Shelf, index: i32) *u8 {
        return @ptrCast(&self.cells[@intCast(index)]);
    }
};

test "a typed slot return is over bytes" {
    var shelf = Shelf{ .table = forms.Store.implement(Shelf).*, .cells = .{ 3, 4 } };
    const store = forms.Store{ .ptr = @ptrCast(&shelf), .vtable = &shelf.table };
    try expectEqual(1043, forms.storeDrive(store));
    try expectEqual(104, shelf.cells[1]);
    const native = forms.storeNew();
    const cell: *i32 = @ptrCast(@alignCast(native.at(0)));
    cell.* += 8;
    const read: *const i32 = @ptrCast(@alignCast(native.peek(0)));
    try expectEqual(9, read.*);
}

const Fixed = extern struct {
    table: forms.raw.fm_tab,
    start: i32,

    pub fn value(self: *Fixed, add: i32) i32 {
        return self.start + add;
    }

    fn of(self: *Fixed, start: i32) forms.Tab {
        self.* = .{ .table = forms.Tab.implement(Fixed).*, .start = start };
        return .{ .ptr = @ptrCast(self), .vtable = &self.table };
    }
};

const Sinks = extern struct {
    table: forms.raw.fm_sink,
    calls: i32 = 0,
    cell: i32 = 0,
    first: Fixed = undefined,
    second: Fixed = undefined,

    fn check(seed: i32) forms.StatusError!void {
        if (seed < 0) return error.Bad;
    }

    pub fn make(_: *Sinks, seed: i32) forms.StatusError!i32 {
        try check(seed);
        return seed * 2;
    }

    pub fn split(_: *Sinks, seed: i32, low: *i32, high: *i32) forms.StatusError!void {
        low.* = seed;
        high.* = seed + 1;
        try check(seed);
    }

    pub fn note(self: *Sinks, seen: *i32) void {
        self.calls += 1;
        seen.* = 1;
    }

    pub fn count(self: *Sinks) i32 {
        return self.calls + 6;
    }

    pub fn tabs(self: *Sinks, seed: i32, first: *forms.Tab, second: *forms.Tab) forms.StatusError!void {
        first.* = self.first.of(40);
        second.* = self.second.of(70);
        try check(seed);
    }

    pub fn map(self: *Sinks, seed: i32) forms.StatusError!*u8 {
        self.cell = seed;
        try check(seed);
        return @ptrCast(&self.cell);
    }

    pub fn look(self: *Sinks) *u8 {
        self.cell = 4;
        return @ptrCast(&self.cell);
    }

    pub fn pair(_: *Sinks, seed: i32) forms.StatusError!forms.Pair {
        try check(seed);
        return .{ .left = seed, .right = seed + 1 };
    }
};

test "implemented slots that fail or are given null" {
    var sinks = Sinks{ .table = forms.Sink.implement(Sinks).* };
    const sink = forms.Sink{ .ptr = @ptrCast(&sinks), .vtable = &sinks.table };
    try expectEqual(0, forms.sinkDrive(sink));
    try expectEqual(2, sinks.calls);
}

const MyAlpha = extern struct {
    table: forms.raw.fm_alpha,
    pix: forms.raw.fm_pix,
    drops: i32 = 0,

    pub fn take(self: *MyAlpha) forms.AlphaPix {
        return .{ .handle = &self.pix, .source = undefined };
    }

    pub fn drop(self: *MyAlpha, pix: forms.AlphaPix) void {
        self.drops += if (pix.handle == &self.pix) 1 else 100;
    }
};

const MyBeta = extern struct {
    table: forms.raw.fm_beta,
    pix: forms.raw.fm_pix,
    drops: i32 = 0,

    pub fn take(self: *MyBeta) forms.BetaPix {
        return .{ .handle = &self.pix, .source = undefined };
    }

    pub fn drop(self: *MyBeta, pix: forms.BetaPix) forms.StatusError!void {
        self.drops += if (pix.handle == &self.pix) 1 else 100;
    }
};

test "one owner per release" {
    const alpha = forms.alphaNew();
    const beta = forms.betaNew();
    var first: forms.AlphaPix = alpha.take();
    var second: forms.BetaPix = beta.take();
    var third: forms.Pix = forms.pixNew();
    try expectEqual(10, first.handle.w);
    try expectEqual(20, second.handle.w);
    try expectEqual(30, third.pixWidth());
    first.deinit();
    try second.close();
    third.deinit();
    try expectEqual(111, forms.dropped());

    var mine = MyAlpha{ .table = forms.Alpha.implement(MyAlpha).*, .pix = .{ .w = 7, .h = 0 } };
    var other = MyBeta{ .table = forms.Beta.implement(MyBeta).*, .pix = .{ .w = 7, .h = 0 } };
    try expectEqual(7, forms.alphaDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
    try expectEqual(7, forms.betaDrive(.{ .ptr = @ptrCast(&other), .vtable = &other.table }));
    try expectEqual(1, mine.drops);
    try expectEqual(1, other.drops);
}

const KeyProbe = struct {
    var seen: i32 = 0;
    var held: forms.Key = undefined;

    fn take(_: *i32, key: forms.Key) void {
        seen = key.keyId();
    }

    fn mint(_: *i32, out_key: *forms.Key) forms.Status {
        out_key.* = held;
        return .ok;
    }
};

const MyRing = extern struct {
    table: forms.raw.fm_ring,
    held: *forms.raw.fm_key,

    pub fn open(self: *MyRing) forms.StatusError!forms.Key {
        return .{ .handle = self.held };
    }

    pub fn done(self: *MyRing, key: forms.Key) bool {
        return key.handle == self.held;
    }

    pub fn peek(self: *MyRing) forms.Key {
        return .{ .handle = self.held };
    }
};

test "borrowed handles" {
    const main = forms.keyMain();
    var other: forms.Key = undefined;
    forms.keyGet(&other);
    try expectEqual(5, main.keyId());
    try expectEqual(6, other.keyId());
    try expectEqual(56, main.keyPair(other));
    try expectEqual(50, main.keyPair(null));

    var context: i32 = 0;
    KeyProbe.held = other;
    forms.keys(&context, KeyProbe.take);
    try expectEqual(6, KeyProbe.seen);
    try expectEqual(6, forms.mint(&context, KeyProbe.mint));
    try expectEqual(main.handle, main.entryOf().key.handle);

    const ring = forms.ringNew();
    const opened = try ring.open();
    try expectEqual(true, ring.done(opened));
    try expectEqual(6, ring.peek().keyId());

    var mine = MyRing{ .table = forms.Ring.implement(MyRing).*, .held = main.handle };
    try expectEqual(55, forms.ringDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
}

var keys_seen: i32 = 0;

fn takeKeys(_: *i32, each: []const forms.Key) void {
    keys_seen = @as(i32, @intCast(each.len)) * 100 + each[0].keyId() * 10 + each[1].keyId();
}

const MyKeys = extern struct {
    table: forms.raw.fm_keyset,

    pub fn sum(_: *MyKeys, keys: []const forms.Key) i32 {
        return @as(i32, @intCast(keys.len)) * 100 + keys[0].keyId() * 10 + keys[1].keyId();
    }
};

test "sequences of handles" {
    var keys: [2]forms.Key = undefined;
    keys[0] = forms.keyMain();
    forms.keyGet(&keys[1]);
    try expectEqual(56, forms.countKeys(&keys));
    const list = forms.keyList();
    try expectEqual(2, list.len);
    try expectEqual(6, list[1].keyId());
    var group = std.mem.zeroes(forms.Group);
    group = group.withItems(&keys);
    try expectEqual(56, forms.groupSum(&group));
    try expectEqual(5, group.items()[0].keyId());
    var context: i32 = 0;
    forms.keysEach(&context, takeKeys);
    try expectEqual(256, keys_seen);
    var mine = MyKeys{ .table = forms.Keyset.implement(MyKeys).* };
    try expectEqual(256, forms.keysetDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
}

const MyLens = extern struct {
    table: forms.raw.fm_lens,

    pub fn read(_: *MyLens, pair: *const forms.Pair) i32 {
        return pair.left * 10 + pair.right;
    }
};

test "a const struct handed to an implemented slot" {
    var lens = MyLens{ .table = forms.Lens.implement(MyLens).* };
    try expectEqual(34, forms.lensDrive(.{ .ptr = @ptrCast(&lens), .vtable = &lens.table }));
}

const MyHook = struct {
    value: i32 = 7,

    pub fn flag(self: *MyHook, out: *i32) void {
        out.* = self.value;
    }
};

test "a callback typedef of a struct field" {
    var mine = MyHook{};
    var hook = std.mem.zeroes(forms.Hook);
    hook = hook.withUser(MyHook, &mine);
    try expectEqual(7, forms.hookRun(&hook));
}

test "fixed arrays of projected types" {
    var filled: forms.Grid = undefined;
    forms.gridFill(&filled);
    try expectEqual(forms.Mood.wild, filled.moods[0]);
    try expectEqual(forms.Mood.calm, filled.moods[1]);
    try expectEqual(4, filled.pairs[1].right);
    try expectEqual(6, filled.keys[1].keyId());
    var built = forms.Grid{
        .moods = .{ .calm, .wild, .calm },
        .pairs = .{ .{ .left = 2, .right = 0 }, .{ .left = 0, .right = 3 } },
        .keys = .{ forms.keyMain(), filled.keys[1] },
    };
    try expectEqual(1241, forms.gridSum(&built));
}

test "fixed arrays with a count" {
    var filled: forms.Palette = undefined;
    forms.paletteFill(&filled);
    try expectEqual(3, filled.moods().len);
    try expectEqual(forms.Mood.wild, filled.moods()[2]);
    try expectEqual(3, filled.pairs()[1].left);
    filled.pairs()[1].left = 7;
    try expectEqual(3228, forms.paletteSum(&filled));
    const empty = std.mem.zeroes(forms.Palette);
    var built = empty
        .withMoods(&.{ .calm, .wild })
        .withPairs(&.{ .{ .left = 0, .right = 0 }, .{ .left = 0, .right = 0 }, .{ .left = 5, .right = 0 } });
    try expectEqual(2, built.moods().len);
    try expectEqual(2315, forms.paletteSum(&built));
}

test "pointers in struct fields" {
    var filled: forms.Links = undefined;
    forms.linksFill(&filled);
    try expectEqual(1, filled.first.left);
    try expectEqual(4, filled.second.right);
    try expect(filled.maybe == null);
    try expectEqual(5, filled.payload(i32).*);
    try expectEqual(7, @intFromPtr(filled.window));
    try expectEqual(2, @intFromPtr(filled.cols()[1]));
    try std.testing.expectEqualStrings("cde", std.mem.span(filled.files()[1]));
    try expectEqual(5375041, forms.linksSum(&filled));
    const first = forms.Pair{ .left = 2, .right = 0 };
    var second = forms.Pair{ .left = 0, .right = 3 };
    const maybe = forms.Pair{ .left = 1, .right = 0 };
    var payload: i32 = 4;
    var cols = [_]?*anyopaque{@ptrFromInt(3)};
    var files = [_][*:0]const u8{"xy"};
    var links: forms.Links = undefined;
    links.first = &first;
    links.second = &second;
    links.maybe = &maybe;
    links.window = @ptrFromInt(6);
    links = links.withPayload(&payload).withCols(&cols).withFiles(&files);
    try expectEqual(2364132, forms.linksSum(&links));
}

var addresses_seen: usize = 0;

fn onAddresses(_: *i32, items: []const ?*anyopaque) void {
    addresses_seen = @intFromPtr(items[0]) * 10 + @intFromPtr(items[1]);
}

const MyPlaces = extern struct {
    table: forms.raw.fm_places,

    pub fn take(_: *MyPlaces, items: []const ?*anyopaque) i32 {
        return @intCast(@intFromPtr(items[0]) * 10 + @intFromPtr(items[1]));
    }
};

test "sequences of addresses" {
    const items = [_]?*anyopaque{ @ptrFromInt(4), @ptrFromInt(2) };
    try expectEqual(42, forms.addressesSum(&items));
    const list = forms.addresses();
    try expectEqual(2, list.len);
    try expectEqual(2, @intFromPtr(list[1]));
    var context: i32 = 0;
    forms.addressesEach(&context, onAddresses);
    try expectEqual(12, addresses_seen);
    var mine = MyPlaces{ .table = forms.Places.implement(MyPlaces).* };
    try expectEqual(12, forms.placesDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
}

const MyRenamer = extern struct {
    table: forms.raw.fm_renamer,

    pub fn rename(_: *MyRenamer, name: *[*:0]const u8) forms.StatusError!void {
        name.* = "newer";
    }

    pub fn limit(_: *MyRenamer) i32 {
        return 3;
    }
};

test "owners that hold their release" {
    var lease: forms.raw.fm_lease = undefined;
    var claim: forms.raw.fm_claim = undefined;
    forms.leaseMake(&lease);
    forms.claimMake(&claim);
    forms.deinit(&lease);
    forms.deinit(&claim);
    try expectEqual(11, forms.ended());
}

const MyBinder = struct {
    table: forms.raw.fm_binder,

    pub fn bind(self: *MyBinder, notes: []const forms.Note) i32 {
        _ = self;
        const value: *const i32 = @ptrCast(@alignCast(notes[0].handle.handle.?));
        return @as(i32, @intCast(notes.len)) * 30 + 5 + value.*;
    }
};

test "lent values of a struct that an owner struct ends" {
    var held: forms.raw.fm_note_handle = undefined;
    forms.noteMake(&held);
    const note = forms.Note{ .handle = @ptrCast(held.ref) };
    try expectEqual(14, forms.notesSum(&.{ note, note }));
    var mine = MyBinder{ .table = forms.Binder.implement(MyBinder).* };
    try expectEqual(72, forms.binderDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
    forms.deinit(&held);
    try expectEqual(7, forms.noteDropped());
}

test "a text replaced through a pointer to it" {
    var name: [*:0]const u8 = "old";
    try forms.rename(&name);
    try std.testing.expectEqualStrings("renamed", std.mem.span(name));
    var label: [*:0]const u8 = "a";
    forms.relabel(&label);
    try std.testing.expectEqualStrings("b", std.mem.span(label));
    var other: ?[*:0]const u8 = "x";
    forms.renameMaybe(&other);
    try expect(other == null);
    forms.renameMaybe(&other);
    try std.testing.expectEqualStrings("set", std.mem.span(other.?));
    var mine = MyRenamer{ .table = forms.Renamer.implement(MyRenamer).* };
    try expectEqual(53, forms.renamerDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
}

var cmd_seen: ?*forms.raw.fm_cmd = null;

fn onCmd(_: *i32, cmd: forms.CmdHandle) void {
    cmd_seen = cmd.handle;
}

const MyQueue = extern struct {
    table: forms.raw.fm_queue,
    held: forms.CmdHandle,

    pub fn current(self: *MyQueue) forms.StatusError!forms.CmdHandle {
        return self.held;
    }

    pub fn submit(self: *MyQueue, cmds: []const forms.CmdHandle) i32 {
        return @as(i32, @intCast(cmds.len)) * 100 + @intFromBool(cmds[1].handle == self.held.handle);
    }
};

test "lent handles of an owned type" {
    var owned = forms.cmdNew(4);
    defer owned.deinit();
    var cmds = [_]forms.CmdHandle{ .{ .handle = owned.handle }, forms.cmdMain() };
    try expectEqual(49, forms.cmdSum(&cmds));
    var batch: forms.Batch = undefined;
    batch.head = forms.cmdMain();
    batch = batch.withItems(&cmds);
    try expectEqual(949, forms.batchSum(&batch));
    try expect(batch.items()[0].handle == owned.handle);
    var context: i32 = 0;
    forms.cmdEach(&context, onCmd);
    try expect(cmd_seen == cmds[1].handle);
    const queue = forms.queueNew();
    try expect((try queue.current()).handle == cmds[1].handle);
    var mine = MyQueue{ .table = forms.Queue.implement(MyQueue).*, .held = cmds[1] };
    try expectEqual(201, forms.queueDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
}

const Ear = struct {
    total: i32 = 0,
};

fn onEar(ear: *Ear, bytes: []const u8) void {
    ear.total += bytes[0];
}

test "a callback a slot keeps" {
    const keeper = forms.keeperNew();
    var ear = Ear{};
    try std.testing.expectError(forms.StatusError.Bad, keeper.keep(seqOf(&ear, onEar), 0));
    try keeper.keep(seqOf(&ear, onEar), 1);
    keeper.fire();
    keeper.maybe(seqOf(&ear, onEar));
    try expectEqual(7, ear.total);
    var pass = std.mem.zeroes(forms.PassDesc);
    try expectEqual(5, forms.passRun(&pass));
    var recorder = Recorder{ .add = 10 };
    const recorded = pass.withUser(Recorder, &recorder);
    try expectEqual(11, forms.passRun(&recorded));
}

const Recorder = struct {
    add: i32,

    pub fn record(self: *Recorder, arg1: i32) i32 {
        return arg1 + self.add;
    }
};

fn failOut(_: *State, runs: *bool, total: *i32, mood: *forms.Mood, pair: *forms.Pair) forms.Status {
    runs.* = true;
    total.* = 2;
    mood.* = .wild;
    pair.* = .{ .left = 1, .right = 3 };
    return .bad;
}

fn failOutUnwritten(_: *State, _: *bool, _: *i32, _: *forms.Mood, _: *forms.Pair) forms.Status {
    return .bad;
}

fn failMint(_: *i32, out_key: *forms.Key) forms.Status {
    out_key.* = forms.keyMain();
    return .bad;
}

fn failMintUnwritten(_: *i32, _: *forms.Key) forms.Status {
    return .bad;
}

test "a failed callback zeroes its outputs" {
    var state = State{};
    var ok = forms.ask(&state, failOut) == -1;
    ok = forms.left(-1) == 1 and ok;
    ok = forms.ask(&state, failOutUnwritten) == -1 and ok;
    ok = forms.left(-1) == 1 and ok;
    forms.watch(2, &state, failOutUnwritten);
    ok = forms.poke(2) == -1 and ok;
    ok = forms.left(-1) == 1 and ok;
    forms.unwatch(2);
    const host = forms.hostNew();
    ok = std.meta.isError(host.query(outOf(&state, failOutUnwritten))) and ok;
    var context: i32 = 0;
    ok = forms.mint(&context, failMint) == -1 and ok;
    ok = forms.left(-1) == 1 and ok;
    ok = forms.mint(&context, failMintUnwritten) == -1 and ok;
    ok = forms.left(-1) == 1 and ok;
    try expect(ok);
}

test "a pointer to a const pointer is not itself const" {
    const renamed = @typeInfo(@TypeOf(forms.raw.fm_rename)).@"fn".params[0].type.?;
    try expect(renamed == [*c][*c]const u8);
    var names = [_][*:0]const u8{ "ab", "cde" };
    try expectEqual(5, forms.namesLength(&names));
    const roster = (forms.Roster{ .names_raw = null, .count = 0 }).withNames(&names);
    try expectEqual(2, roster.names().len);
    try expectEqual(5, forms.rosterLength(&roster));
}

fn locate(_: *i32, found: **forms.Vec) forms.Status {
    forms.vecFirst(found);
    return .ok;
}

fn refuseLocate(_: *i32, found: **forms.Vec) forms.Status {
    forms.vecFirst(found);
    return .bad;
}

const MyFinder = extern struct {
    table: forms.raw.fm_finder,

    pub fn find(_: *MyFinder, key: i32) forms.StatusError!*forms.Vec {
        return forms.vecFind(key);
    }

    pub fn maybe(_: *MyFinder, key: i32) forms.StatusError!?*const forms.Vec {
        return forms.vecSeek(key);
    }
};

test "a struct C keeps is handed out as a pointer" {
    const found = try forms.vecFind(1);
    try expectEqual(3, found.x);
    found.x = 30;
    try expectEqual(37, forms.vecTotal());
    found.x = 3;
    try expect(std.meta.isError(forms.vecFind(7)));
    try expect(try forms.vecSeek(9) == null);
    try expectEqual(4, (try forms.vecSeek(1)).?.y);
    var first: *forms.Vec = undefined;
    forms.vecFirst(&first);
    try expectEqual(2, first.y);
    const finder = forms.finderNew();
    try expectEqual(3, (try finder.find(1)).x);
    try expect(try finder.maybe(5) == null);
    var mine: MyFinder = undefined;
    mine.table = forms.Finder.implement(MyFinder).*;
    try expectEqual(0, forms.finderDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
    var context: i32 = 0;
    try expectEqual(1, forms.vecLocate(&context, locate));
    try expectEqual(0, forms.vecLocate(&context, refuseLocate));
}

const MyPool = extern struct {
    table: forms.raw.fm_pool,

    pub fn both(_: *MyPool, first: **forms.Vec, second: *?*const forms.Vec) forms.StatusError!void {
        return forms.vecBoth(first, second);
    }

    pub fn count(_: *MyPool, found: **forms.Vec) i32 {
        return forms.vecCount(found);
    }

    pub fn probe(_: *MyPool, key: i32, found: *?*forms.Vec) forms.ProbeError!forms.Probe {
        return forms.vecProbe(key, found);
    }
};

fn gather(_: *i32, first: **forms.Vec, second: *?*const forms.Vec) forms.Status {
    forms.vecFirst(first);
    var found: *forms.Vec = undefined;
    forms.vecFirst(&found);
    second.* = found;
    return .ok;
}

fn refuseGather(context: *i32, first: **forms.Vec, second: *?*const forms.Vec) forms.Status {
    _ = gather(context, first, second);
    return .bad;
}

fn tally(_: *i32, found: **forms.Vec) i32 {
    return forms.vecCount(found);
}

fn scout(_: *i32, found: *?*forms.Vec) forms.Probe {
    var first: *forms.Vec = undefined;
    forms.vecFirst(&first);
    found.* = first;
    return .miss;
}

test "outputs beside a return or each other go through parameters" {
    var first: *forms.Vec = undefined;
    var second: ?*const forms.Vec = null;
    try forms.vecBoth(&first, &second);
    try expectEqual(1, first.x);
    try expectEqual(3, second.?.x);
    var counted: *forms.Vec = undefined;
    try expectEqual(2, forms.vecCount(&counted));
    try expectEqual(3, counted.x);
    var probed: ?*forms.Vec = null;
    try expectEqual(.hit, try forms.vecProbe(0, &probed));
    try expectEqual(1, probed.?.x);
    try expectEqual(.miss, try forms.vecProbe(1, &probed));
    try expect(probed == null);
    probed = counted;
    try expect(std.meta.isError(forms.vecProbe(2, &probed)));
    try expect(probed == null);
    const pool = forms.poolNew();
    try pool.both(&first, &second);
    try expectEqual(2, pool.count(&counted));
    try expectEqual(.hit, try pool.probe(0, &probed));
    var mine: MyPool = undefined;
    mine.table = forms.Pool.implement(MyPool).*;
    try expectEqual(0, forms.poolDrive(.{ .ptr = @ptrCast(&mine), .vtable = &mine.table }));
    var context: i32 = 0;
    try expectEqual(11, forms.vecGather(&context, gather));
    try expectEqual(0, forms.vecGather(&context, refuseGather));
    try expectEqual(23, forms.vecTally(&context, tally));
    try expectEqual(11, forms.vecScout(&context, scout));
}

test "a callback reads the texts C hands it" {
    var state = State{};
    try expectEqual(3105, forms.namesEach(&state, sumNames));
    try expectEqual(2005, forms.labelsEach(&state, sumNames));
}

test "a command a callback hands C is ended once, by C or by the failure" {
    var state = State{};
    const ended = forms.cmdEnded();
    try expectEqual(7, forms.cmdTake(&state, give));
    try expectEqual(ended + 1, forms.cmdEnded());
    const Give = struct {
        fn call(user: ?*anyopaque, cmd: *?*forms.raw.fm_cmd) callconv(.c) forms.raw.fm_status {
            var made: forms.Cmd = undefined;
            const status = give(@ptrCast(@alignCast(user.?)), &made);
            cmd.* = @ptrCast(made.handle);
            return @intCast(@intFromEnum(status));
        }
    };
    try expectEqual(7, forms.feederNew().take(.{ .context = @ptrCast(&state), .function = @ptrCast(&Give.call) }));
    try expectEqual(ended + 2, forms.cmdEnded());
    try expectEqual(-1, forms.cmdTake(&state, abandon));
    try expectEqual(ended + 3, forms.cmdEnded());
    try expectEqual(-1, forms.cmdTake(&state, keep));
    try expectEqual(ended + 3, forms.cmdEnded());
}

test "a callback receives the table type the caller chose" {
    var state = State{};
    try expectEqual(75, forms.tabVisit(forms.Tab, &state, visit));
    try expectEqual(5, state.total);
    try expectEqual(41, forms.tabPeek(forms.Tab, &state, peek));
    try expectEqual(1, state.calls);
}

test "a command for an output C did not ask for is ended" {
    var state = State{};
    const ended = forms.cmdEnded();
    try expectEqual(0, forms.cmdOffer(&state, give));
    try expectEqual(ended + 1, forms.cmdEnded());
    try expectEqual(1, forms.cmdOffer(&state, abandon));
    try expectEqual(ended + 2, forms.cmdEnded());
    try expectEqual(1, forms.cmdOffer(&state, keep));
    try expectEqual(ended + 2, forms.cmdEnded());
}

test "a slot that fails ends the owners it assigned" {
    var mine: MyMinter = undefined;
    mine.table = forms.Minter.implement(MyMinter).*;
    const minter = forms.Minter{ .ptr = @ptrCast(&mine), .vtable = &mine.table };
    const ended = forms.cmdEnded();
    try expectEqual(34, forms.minterDrive(minter, 3));
    try expectEqual(ended + 2, forms.cmdEnded());
    try expectEqual(-1, forms.minterDrive(minter, -3));
    try expectEqual(ended + 3, forms.cmdEnded());
}

test "a slot ends the owners it assigned to outputs C did not ask for" {
    var mine: MyMinter = undefined;
    mine.table = forms.Minter.implement(MyMinter).*;
    const minter = forms.Minter{ .ptr = @ptrCast(&mine), .vtable = &mine.table };
    const ended = forms.cmdEnded();
    try expectEqual(3, forms.minterUnasked(minter, 3));
    try expectEqual(ended + 3, forms.cmdEnded());
}
