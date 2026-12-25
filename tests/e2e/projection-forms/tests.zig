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

test "slots that take callbacks" {
    const host = forms.hostNew();
    var fed = State{};
    host.feed(&fed, onBytes);
    try expectEqual(100, fed.total);
    var asked = State{};
    try host.query(&asked, onOut);
    var later = State{};
    host.later(&later, onStep);
    try expectEqual(2, later.total);
    var seen = State{};
    host.listen(&seen, onTable);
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
