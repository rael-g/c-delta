const std = @import("std");
const probe = @import("probe.zig");
const extra = @import("extra.zig");
const raw = probe.raw;

const expect = std.testing.expect;
const expectEqual = std.testing.expectEqual;
const expectError = std.testing.expectError;
const expectEqualStrings = std.testing.expectEqualStrings;
const expectEqualSlices = std.testing.expectEqualSlices;

const long_text = 300;

test "every declaration compiles" {
    std.testing.refAllDecls(probe);
    std.testing.refAllDecls(extra);
    std.testing.refAllDecls(probe.Box);
    std.testing.refAllDecls(probe.Item);
    std.testing.refAllDecls(probe.Shape);
    std.testing.refAllDecls(probe.Sink);
    std.testing.refAllDecls(probe.Source);
    std.testing.refAllDecls(probe.Logger);
    std.testing.refAllDecls(probe.Node);
    std.testing.refAllDecls(probe.Stream);
    std.testing.refAllDecls(probe.Holder);
}

test "constants and enumerations" {
    try expect(probe.limit == 64 and probe.mask == 4294967295 and probe.io_fail == -1);
    try expect(probe.isEven(4) and !probe.isEven(3));
    try expect(probe.mix(.red, .red) == .red and probe.mix(.red, .green) == .blue);
    try expect(probe.allows(.{ .read = true, .write = true }, .{ .write = true }));
    try expect(!probe.allows(.{ .read = true }, .{ .write = true }));
    try expect(@as(u32, @bitCast(probe.Access.all)) == 3);
}

test "owners" {
    var box = try probe.boxOpen(5);
    var other = try probe.boxOpen(3);
    try expectEqual(5, box.boxValue());
    try expectEqual(8, box.boxSum(other));
    try expectEqual(5, box.boxSum(null));
    try expectEqual(2, probe.boxLive());
    other.boxTake();
    try box.close();
    try expectEqual(0, probe.boxLive());

    var empty = try probe.boxOpen(0);
    try expectError(error.Gone, empty.close());
    try expectError(error.Bad, probe.boxOpen(-1));
    try expectEqual(0, probe.boxLive());

    var counter = probe.counterNew(10);
    defer counter.deinit();
    try expectEqual(10, counter.counterNext());
    try expectEqual(11, counter.counterNext());

    var found = probe.nameFind(7).?;
    try expectEqualStrings("seven", found.nameText());
    try expect(probe.nameFind(1) == null);
    found.deinit();

    var held = probe.refMake(9);
    try expectEqual(9, probe.refLive());
    probe.deinit(&held);
    try expectEqual(0, probe.refLive());
}

test "texts" {
    try expectEqualStrings("hi", probe.greeting());
    try expect(probe.missing(false) == null);
    try expectEqualStrings("here", probe.missing(true).?);
    const long: [:0]const u8 = "a" ** long_text;
    try expectEqual(4, probe.textLength("four"));
    try expectEqual(0, probe.textLength(null));
    try expectEqual(long_text, probe.textLength(long));
    try expectEqual('a' + 'b', probe.textBytes("ab"));
    try expectEqual(long_text * 'a', probe.textBytes(long));
    var storage: [8]u8 = undefined;
    try expectEqual(4, probe.joinNames(&.{ "ab", "cd" }, &storage));
    try expectEqualStrings("abcd", storage[0..4]);
}

test "sequences" {
    const from = [_]f32{ 1, 2 };
    var to: [2]f32 = undefined;
    probe.scale(&from, &to, 3);
    try expect(to[0] == 3 and to[1] == 6);
    var bytes: [8]u8 = undefined;
    const produced = probe.fill(&bytes);
    try expect(produced.len == 3 and produced[2] == 3);
    var evens: [5]i32 = undefined;
    const split = probe.split(&.{ 0, 1, 2, 3, 4 }, &evens);
    try expect(split.len == 3 and split[2] == 4);
    var bumped: i32 = 4;
    probe.bump(&bumped);
    var quotient: i32 = undefined;
    var remainder: i32 = undefined;
    probe.divide(17, 5, &quotient, &remainder);
    try expect(bumped == 5 and quotient == 3 and remainder == 2);
}

test "statuses" {
    var first: i32 = undefined;
    var second: i32 = undefined;
    try expectEqual(probe.Status.more, try probe.step(0, &first));
    try expectEqual(probe.Status.ok, try probe.step(1, &second));
    try expect(first == 1 and second == 2);
    try expectError(error.Bad, probe.step(-1, &first));
    try expectError(error.IoFail, probe.io(2));
    try expectEqual(probe.ProbeStatus.io_again, try probe.io(1));
    try probe.check(1);
    try expectError(error.Gone, probe.check(-1));
}

const Shelf = extern struct {
    table: raw.pr_vault,
    data: [2]probe.Vec,
    marks: [2]i32 = .{ 4, 7 },

    pub fn poke(_: *Shelf, data: *u8) void {
        @as(*i32, @ptrCast(@alignCast(data))).* = 4;
    }

    pub fn peek(_: *Shelf, data: *const u8) i32 {
        return @as(*const i32, @ptrCast(@alignCast(data))).*;
    }

    pub fn ids(self: *Shelf) []const i32 {
        return &self.marks;
    }

    pub fn cells(self: *Shelf, count: i32) []probe.Vec {
        return self.data[0..@intCast(count)];
    }

    pub fn at(self: *Shelf, index: i32) *probe.Vec {
        return &self.data[@intCast(index)];
    }

    pub fn first(self: *Shelf) *const probe.Vec {
        return &self.data[0];
    }

    pub fn weigh(_: *Shelf, vec: ?*const probe.Vec) i32 {
        return if (vec) |v| @intFromFloat(v.y) else 4;
    }
};

test "returned pointers to structs" {
    const origin = probe.vecOrigin();
    origin.x = 5.0;
    try expectEqual(5.0, probe.vecOrigin().x);
    try expectEqual(1.0, probe.vecUnit().y);
    try expect(probe.vecFind(9) == null and probe.vecFind(1).?.x == 3.0);

    const native = probe.vaultNative();
    try expectEqual(1.0, native.first().x);
    try expectEqual(8, probe.vaultDrive(native));
    try expectEqual(7.0, native.at(1).y);

    var name: [:0]const u8 = undefined;
    probe.vaultName(&name);
    try expectEqualStrings("vault", name);
    try expectEqualStrings("title", (try probe.vaultTitle(1)).?);
    try expect(try probe.vaultTitle(0) == null);
    try expectError(error.Bad, probe.vaultTitle(-1));
    var label: [:0]const u8 = undefined;
    probe.depotNative().label(&label);
    try expectEqualStrings("depot", label);

    const given = probe.Vec{ .x = 4.0, .y = 5.0 };
    try expectEqual(9, probe.vecSum(&given));
    try expectEqual(-1, probe.vecSum(null));
    try expectEqual(9, native.weigh(&given));
    try expectEqual(499, probe.vaultWeigh(native));

    const lent = probe.vaultLend(probe.Vec);
    try expectEqual(3.0, @as([*]probe.Vec, @ptrCast(lent))[1].x);
    try expectEqual(lent, try probe.vaultBorrow(probe.Vec, 0));
    const lender = probe.lenderNative();
    try expectEqual(@intFromPtr(lent), @intFromPtr(lender.lend()));
    try expectEqual(@intFromPtr(lent), @intFromPtr(try lender.borrow(0)));
    try expectError(error.Bad, lender.borrow(-1));
    try expectEqual(102, probe.lenderRead(lender));
    var till = Till{ .table = probe.Lender.implement(Till).*, .cell = .{ .x = 2.0, .y = 0.0 } };
    try expectEqual(200, probe.lenderRead(.{ .ptr = &till, .vtable = &till.table }));
    const several = [_]probe.Vault{ native, native, native };
    var scratch: [4]*anyopaque = undefined;
    const gallery = probe.galleryNative();
    try expectEqual(3, probe.vaultSum(&several, &scratch));
    try expectEqual(0, probe.vaultSum(&.{}, &.{}));
    try expectEqual(3, gallery.sum(&several, &scratch));
    try expectEqual(200, probe.galleryDrive(gallery));
    const depot = probe.depotNative();
    var item = depot.take();
    var coin = try depot.mint();
    try expectEqual(2, probe.depotLent());
    item.deinit();
    try coin.close();
    try expectEqual(0, probe.depotLent());
    try depot.melt(try depot.mint());
    try expectEqual(0, probe.depotLent());
    var cell: i32 align(4) = 0;
    native.poke(@ptrCast(&cell));
    try expectEqual(9, native.peek(@ptrCast(&cell)));
    try expectEqual(909, probe.vaultTouch(native));
    try expectEqualSlices(i32, &.{ 2, 3, 5 }, probe.vaultMarks());
    try expectEqual(0, probe.vaultBlob().len);
    try expectEqual(0, probe.vaultRow(0).len);
    try expectEqual(3.0, probe.vaultRow(2)[1].x);
    try expectEqual(3, native.ids().len);
    try expectEqual(1.0, native.cells(2)[0].x);
    try expectEqual(1003, probe.vaultTotal(native));

    var shelf = Shelf{ .table = probe.Vault.implement(Shelf).*, .data = .{ .{ .x = 10.0, .y = 0.0 }, .{ .x = 0.0, .y = 0.0 } } };
    try expectEqual(17, probe.vaultDrive(.{ .ptr = &shelf, .vtable = &shelf.table }));
    try expectEqual(7.0, shelf.data[1].y);
    try expectEqual(304, probe.vaultWeigh(.{ .ptr = &shelf, .vtable = &shelf.table }));
    try expectEqual(1100, probe.vaultTotal(.{ .ptr = &shelf, .vtable = &shelf.table }));
    try expectEqual(404, probe.vaultTouch(.{ .ptr = &shelf, .vtable = &shelf.table }));
}

const Till = extern struct {
    table: raw.pr_lender,
    cell: probe.Vec,

    pub fn lend(self: *Till) *u8 {
        return @ptrCast(&self.cell);
    }

    pub fn borrow(self: *Till, _: i32) probe.StatusError!*u8 {
        return self.lend();
    }
};

const Kiosk = extern struct {
    table: raw.pr_stall,
    marks: [2]i32 = .{ 4, 7 },
    cell: probe.Vec = .{ .x = 6.0, .y = 0.0 },
    out: i32 = 0,

    pub fn take(self: *Kiosk) probe.Stamp {
        self.out += 1;
        return .{ .handle = @ptrCast(&self.marks), .source = undefined };
    }

    pub fn drop(self: *Kiosk, stamp: probe.Stamp) void {
        if (@intFromPtr(stamp.handle) == @intFromPtr(&self.marks)) self.out -= 1;
    }

    pub fn ids(self: *Kiosk) []const i32 {
        return &self.marks;
    }

    pub fn first(self: *Kiosk) *probe.Vec {
        return &self.cell;
    }

    pub fn lend(self: *Kiosk) *u8 {
        return @ptrCast(&self.marks[1]);
    }
};

test "an owner ended by a slot" {
    const stall = probe.stallNative();
    var own = stall.take();
    try expectEqual(1, probe.stampsOut());
    own.deinit();
    try expectEqual(0, probe.stampsOut());
    try expectEqual(1014, probe.stallUse(stall));

    var kiosk = Kiosk{ .table = probe.Stall.implement(Kiosk).* };
    const mine = probe.Stall{ .ptr = &kiosk, .vtable = &kiosk.table };
    var lent = mine.take();
    try expectEqual(1, kiosk.out);
    lent.deinit();
    try expectEqual(0, kiosk.out);
    try expectEqual(1167, probe.stallUse(mine));
    try expectEqual(0, kiosk.out);
}

test "an absent slot returns no pointer" {
    const gaps = probe.gapsNative();
    try expect(gaps.spare() == null);
    try expect(gaps.extra() == null);
    try expect(gaps.next() == null);
    try expect(gaps.lend() == null);
    try expect(try gaps.find() == null);
}

const Visits = struct {
    total: i32 = 0,
    calls: i32 = 0,
};

fn visitBelowThree(visits: *Visits, value: i32) bool {
    visits.total += value;
    visits.calls += 1;
    return value < 3;
}

fn keepText(said: *[16]u8, message: [:0]const u8) void {
    @memcpy(said[0..message.len], message);
}

fn keepRaw(message: [*c]const u8, context: ?*anyopaque) callconv(.c) void {
    keepText(@ptrCast(@alignCast(context.?)), std.mem.span(@as([*:0]const u8, @ptrCast(message))));
}

const Speaker = struct {
    table: probe.raw.pr_teller = undefined,

    pub fn tell(_: *Speaker, log: probe.Log) void {
        log.invoke("spoken");
    }

    pub fn hear(_: *Speaker, listen: probe.TellerHearListen) void {
        listen.invoke("listened");
    }
};

test "a slot implemented in Zig invokes the callback C passes" {
    var speaker = Speaker{};
    speaker.table = probe.Teller.implement(Speaker).*;
    const teller = probe.Teller{ .ptr = @ptrCast(&speaker), .vtable = &speaker.table };
    var told: [16]u8 = @splat(0);
    teller.tell(.{ .context = @ptrCast(&told), .function = &keepRaw });
    try expectEqualStrings("spoken", told[0..6]);
    teller.hear(.{ .context = @ptrCast(&told), .function = &keepRaw });
    try expectEqualStrings("listened", told[0..8]);
}

fn keepNames(count: *usize, names: []const ?[*:0]const u8) void {
    count.* = names.len * 10 + std.mem.span(names[2].?).len;
}

fn keepLength(length: *f32, vec: *probe.Vec) void {
    length.* = vec.x + vec.y;
}

fn acceptAll(_: void, _: i32) bool {
    return true;
}

test "callbacks" {
    var visits = Visits{};
    try expectEqual(4, probe.each(10, &visits, visitBelowThree));
    try expect(visits.total == 6 and visits.calls == 4);
    try expectEqual(1, probe.each(1, {}, acceptAll));
    var said: [16]u8 = @splat(0);
    probe.say(&said, keepText);
    try expectEqualStrings("hello", said[0..5]);
    var told: [16]u8 = @splat(0);
    const teller = probe.tellerNative();
    teller.tell(.{ .context = @ptrCast(&told), .function = &keepRaw });
    try expectEqualStrings("told", told[0..4]);
    teller.hear(.{ .context = @ptrCast(&told), .function = &keepRaw });
    try expectEqualStrings("heard", told[0..5]);
    try expectEqual(5, probe.tRead(&.{ .value = 5 }));
    probe.relay(&told, keepText);
    try expectEqualStrings("relayed", told[0..7]);
    var listed: usize = 0;
    probe.list(&listed, keepNames);
    try expect(listed > 30);
    var length: f32 = 0;
    probe.visitVec(&length, keepLength);
    try expect(length == 7);
}

test "structs" {
    var item: probe.Item = undefined;
    probe.itemFill(&item);
    try expect(item.color == .blue and item.access == probe.Access.all and item.enabled());
    try expect(item.values().len == 2 and item.values()[1] == 20 and item.slots[3] == 4);
    try expectEqualStrings("filled", std.mem.span(item.name));
    try expect(item.note == null);

    const values = [_]i32{100};
    const changed = item.withValues(&values).withEnabled(false);
    try expectEqual(2 * 40, probe.itemTotal(&item));
    try expectEqual(-2 * 110, probe.itemTotal(&changed));
    try expectEqualStrings("filled", probe.itemLabel(&item).?);

    const vec = probe.Vec{ .x = 1, .y = 2 };
    const desc = raw.pr_desc{ .kind = 0, .next = null, .size = 12 };
    try expect(probe.vecLength(&vec) == 3);
    try expectEqual(12, probe.descSize(&desc));

    const weighed: i32 = 0x01020304;
    try expectEqual(10, probe.weigh(i32, &weighed, 4));
    try expectEqual(4, probe.weigh(i32, &weighed, 1));

    probe.slot(i32, 1).?.* = 8;
    try expectEqual(8, probe.slot(i32, 1).?.*);
    try expect(probe.slot(i32, 9) == null);
    try expect(probe.default(2, 3) == 6 and probe.default(2, 5) == 10 and probe.square(5) == 25);

    var stream: probe.Stream = undefined;
    probe.streamOpen(&stream);
    try expect(stream.advance(5) == 15 and stream.position == 15);
}

test "enumerations" {
    try expectEqual(3, try probe.colorsCount());
    var colors: [2]probe.Color = undefined;
    try expectEqual(2, (try probe.colors(&colors)).len);
    try expect(colors[1] == .green);
    var painted: [2]probe.Color = undefined;
    probe.paint(&colors, &painted);
    var palette = std.mem.zeroes(probe.Palette);
    palette = palette.withColors(&painted);
    try expect(painted[1] == .blue and palette.colors()[1] == .blue);
    try expectEqual(3, probe.paletteSum(&palette));
    var tinter = Tinter{ .table = probe.Tinter.implement(Tinter).* };
    try expectEqual(1, probe.tintDrive(.{ .ptr = &tinter, .vtable = &tinter.table }));
    var primes: [8]i32 = undefined;
    const listed = probe.primesList(&primes);
    try expect(probe.primesListCount() == 4 and listed.len == 4 and listed[3] == 7);
}

const Tinter = extern struct {
    table: raw.pr_tinter,

    pub fn tint(_: *Tinter, colors: []const probe.Color) i32 {
        return if (colors.len == 2 and colors[0] == .green and colors[1] == .blue) 1 else 0;
    }
};

const Square = extern struct {
    table: raw.pr_shape,
    side: i32,
    described: bool,

    fn init(side: i32, described: bool) Square {
        return .{ .table = probe.Shape.implement(Square).*, .side = side, .described = described };
    }

    pub fn area(self: *Square) i32 {
        return self.side * self.side;
    }

    pub fn resize(self: *Square, factor: i32) probe.StatusError!i32 {
        return if (factor > 0) self.side * self.side * factor else error.Bad;
    }

    pub fn describe(self: *Square, label: [:0]const u8) i32 {
        return if (self.described) @intCast(label.len) else 0;
    }

    fn value(self: *Square) probe.Shape {
        return .{ .ptr = self, .vtable = &self.table };
    }
};

const PlainSquare = extern struct {
    table: raw.pr_shape,
    side: i32,

    pub fn area(self: *PlainSquare) i32 {
        return self.side * self.side;
    }

    pub fn resize(self: *PlainSquare, factor: i32) probe.StatusError!i32 {
        return self.side * self.side * factor;
    }
};

const Grower = extern struct {
    table: raw.pr_grower,

    pub fn fill(self: *Grower, out: *probe.Grown) void {
        _ = self;
        out.* = std.mem.zeroes(probe.Grown);
        out.first = 5;
        out.second = 6;
    }

    pub fn nest(self: *Grower, out: *probe.Nest) void {
        _ = self;
        out.* = std.mem.zeroes(probe.Nest);
        out.inner.first = 5;
        out.inner.second = 6;
        out.pair = .{ out.inner, out.inner };
        out.tail = 3;
    }

    pub fn hold(self: *Grower, out: *probe.Hold) void {
        _ = self;
        out.* = std.mem.zeroes(probe.Hold);
        out.inner.first = 5;
        out.inner.second = 6;
        out.tail = 3;
    }

    pub fn make(self: *Grower) probe.Grown {
        _ = self;
        var grown = std.mem.zeroes(probe.Grown);
        grown.first = 5;
        grown.second = 6;
        return grown;
    }

    pub fn held(self: *Grower) probe.Hold {
        var holder = std.mem.zeroes(probe.Hold);
        holder.inner = self.make();
        holder.tail = 3;
        return holder;
    }

    pub fn query(self: *Grower, fail: i32) probe.StatusError!probe.Grown {
        _ = self;
        if (fail != 0) return error.Bad;
        var grown = std.mem.zeroes(probe.Grown);
        grown.first = 5;
        grown.second = 6;
        return grown;
    }
};

test "sized outputs of a slot" {
    var grower = Grower{ .table = probe.Grower.implement(Grower).* };
    try expectEqual(0, probe.growerDrive(.{ .ptr = &grower, .vtable = &grower.table }));
    try expectEqual(0, probe.nestDrive(.{ .ptr = &grower, .vtable = &grower.table }));
    try expectEqual(0, probe.makeDrive(.{ .ptr = &grower, .vtable = &grower.table }));
}

fn fillGrown(calls: *u8, out: *probe.Grown) void {
    calls.* += 1;
    out.* = std.mem.zeroes(probe.Grown);
    out.first = 5;
    out.second = 6;
}

test "sized output of a callback" {
    var calls: u8 = 0;
    try expectEqual(5, probe.grownVisit(&calls, fillGrown));
}

fn giveGrown(calls: *u8) probe.Grown {
    calls.* += 1;
    var grown = std.mem.zeroes(probe.Grown);
    grown.first = 5;
    grown.second = 6;
    return grown;
}

test "a sized struct a callback returns" {
    var calls: u8 = 0;
    try expectEqual(0, probe.grownTake(&calls, giveGrown));
}

const Sum = struct {
    total: i32 = 0,

    pub fn put(self: *Sum, value: i32, urgent: bool) void {
        self.total += if (urgent) 2 * value else value;
    }
};

const FlushingSum = struct {
    total: i32 = 0,

    pub fn put(self: *FlushingSum, value: i32, urgent: bool) void {
        _ = urgent;
        self.total += value;
    }

    pub fn flush(self: *FlushingSum) i32 {
        return self.total + 1;
    }
};

const Reader = extern struct {
    table: *const raw.pr_source_table,
    position: i32 = 0,

    pub fn read(self: *Reader) i32 {
        self.position += 1;
        return self.position;
    }

    pub fn rewind(self: *Reader) i32 {
        self.position = 0;
        return 1;
    }
};

const Tally = extern struct {
    table: raw.pr_logger,
    total: i32 = 0,

    pub fn write(self: *Tally, value: i32) void {
        self.total += value;
    }
};

const Emitter = struct {
    heard: i32 = 0,

    pub fn boot(_: *Emitter) i32 {
        return 5;
    }

    fn on(self: *Emitter, value: i32) callconv(.c) void {
        self.heard += value;
    }
};

test "callbacks of the items of a list receive the context" {
    var emitter = Emitter{};
    const items = [_]probe.HandlerOf(Emitter){.{ .signal = "first", .on = &Emitter.on }};
    const group = std.mem.zeroInit(probe.Group, .{ .name = "group" }).withUser(Emitter, &emitter, &items);
    try expectEqual(5, probe.groupEmit(&group, 10));
    try expectEqual(10, emitter.heard);
}

const Ticker = struct {
    total: i32 = 0,
    finished: i32 = 0,

    pub fn update(self: *Ticker, ctx: *probe.NodeCtx, dt: i32) i32 {
        ctx.tick += dt;
        self.total += dt;
        return self.total;
    }

    pub fn finish(self: *Ticker) void {
        self.finished += 1;
    }
};

test "tables" {
    const native = probe.shapeNative();
    try expectEqual(6, native.area());
    try expectEqual(18, try native.resize(3));
    try expectError(error.Bad, native.resize(0));
    try expectEqual(2, native.describe("ab"));
    try expectEqual(600 + 5000, probe.shapeDrive(native));

    var square = Square.init(2, true);
    var plain = PlainSquare{ .table = probe.Shape.implement(PlainSquare).*, .side = 3 };
    try expectEqual(400 + 5000, probe.shapeDrive(square.value()));
    try expectEqual(900, probe.shapeDrive(.{ .ptr = &plain, .vtable = &plain.table }));

    var holder: probe.Holder = undefined;
    probe.holderMake(&holder);
    try expectEqual(6, holder.tag);
    try expectEqual(6, holder.shape().area());
    try expectEqual(4, holder.withShape(square.value()).shape().area());

    const sink_native = probe.Sink{
        .ptr = raw.pr_sink_native_context().?,
        .vtable = raw.pr_sink_native(),
    };
    sink_native.put(3, true);
    try expectEqual(6, probe.sinkNativeSum());
    try expectEqual(6, sink_native.flush());

    var sum = Sum{};
    var flushing = FlushingSum{};
    try expectEqual(-1, probe.sinkRun(.{ .ptr = &sum, .vtable = probe.Sink.implement(Sum) }, 4));
    try expectEqual(10, sum.total);
    const flushing_sink = probe.Sink{
        .ptr = &flushing,
        .vtable = probe.Sink.implement(FlushingSum),
    };
    try expectEqual(7, probe.sinkRun(flushing_sink, 4));

    const source_native = probe.sourceOpen();
    try expectEqual(1, source_native.read());
    try expectEqual(1, source_native.rewind());

    var reader = Reader{ .table = probe.Source.implement(Reader) };
    const source = probe.Source{ .ptr = &reader, .vtable = reader.table };
    try expectEqual(1 + 2 + 100 + 1000, probe.sourceDrain(source));

    const logger = probe.loggerNative();
    logger.write(1);
    var tally = Tally{ .table = probe.Logger.implement(Tally).* };
    tally.table.ctx = &tally;
    try expectEqual(70, probe.loggerDrive(logger));
    try expectEqual(7, probe.loggerNativeSum());
    try expectEqual(-1, probe.loggerDrive(.{ .ptr = &tally, .vtable = &tally.table }));
    try expectEqual(6, tally.total);

    var ticker = Ticker{};
    const node = std.mem.zeroInit(probe.Node, .{ .name = "ticker" }).withUser(Ticker, &ticker);
    var ctx = probe.NodeCtx{ .tick = 0 };
    try expectEqual(3, probe.nodeRun(&node, &ctx));
    try expect(ctx.tick == 3 and ticker.finished == 1);
}

test "tables chosen by the caller" {
    const shape = probe.registryGet(probe.Shape, "shape").?;
    const source = probe.registryGet(probe.Source, "source").?;
    try expectEqual(6, shape.area());
    try expectEqual(1, source.read());
    try expect(probe.registryGet(probe.Shape, "none") == null);

    var square = Square.init(4, true);
    probe.registryPut(probe.Shape, "mine", square.value());
    try expectEqual(16, probe.registryGet(probe.Shape, "mine").?.area());
    try expectEqual(1600 + 5000, probe.shapeDrive(probe.registryGet(probe.Shape, "mine").?));

    try expectEqual(6, (try probe.registryFind(probe.Shape, "shape")).area());
    try expectError(error.Gone, probe.registryFind(probe.Shape, "none"));
}

const Hooks = struct {
    fn record(total: *i32, value: i32) void {
        total.* += value;
    }

    fn times(factor: *const i32, value: i32) i32 {
        return value * factor.*;
    }
};

test "contexts kept past the call" {
    var total: i32 = 0;
    var hub = probe.hubNew();
    defer hub.deinit();
    hub.hubOn(&total, Hooks.record);
    hub.hubEmit(3);
    hub.hubEmit(4);
    try expectEqual(7, total);

    const factor: i32 = 6;
    probe.watchSet(1, &factor, Hooks.times);
    try expectEqual(42, probe.watchFire(1, 7));
    probe.watchClear(1);
    try expectEqual(-1, probe.watchFire(1, 7));
}

test "namespaces and shim" {
    const vec = probe.Vec{ .x = 3, .y = 4 };
    try expect(extra.norm(&vec) == 25);
    var pair: extra.raw.ex_pair = undefined;
    pair.first.x = 1;
    pair.second.x = 2;
    extra.raw.ex_swap(&pair);
    try expect(pair.first.x == 2);
    try expect(raw.pr_primes()[2] == 5);
    try expectEqual(-1, @as(isize, @bitCast(@intFromPtr(raw.PR_NO_DATA()))));
}

const Job = struct {
    calls: std.atomic.Value(u32) = .init(0),
    state: probe.JobState = .done,
};

fn jobDone(job: *Job, state: probe.JobState) void {
    job.state = state;
    _ = job.calls.fetchAdd(1, .seq_cst);
}

const Batch = struct {
    items: std.atomic.Value(u32) = .init(0),
    finished: std.atomic.Value(u32) = .init(0),
    late: std.atomic.Value(u32) = .init(0),
};

fn batchBody(batch: *Batch, item: i32) void {
    _ = item;
    if (batch.finished.load(.seq_cst) != 0) _ = batch.late.fetchAdd(1, .seq_cst);
    _ = batch.items.fetchAdd(1, .seq_cst);
}

fn batchDone(batch: *Batch, state: probe.JobState) void {
    _ = state;
    _ = batch.finished.fetchAdd(1, .seq_cst);
}

fn jobDoneRaw(state: probe.raw.pr_job_state, context: ?*anyopaque) callconv(.c) void {
    jobDone(@ptrCast(@alignCast(context.?)), @enumFromInt(state));
}

fn bodyRaw(item: i32, context: ?*anyopaque) callconv(.c) void {
    batchBody(@ptrCast(@alignCast(context.?)), item);
}

fn batchDoneRaw(state: probe.raw.pr_job_state, context: ?*anyopaque) callconv(.c) void {
    batchDone(@ptrCast(@alignCast(context.?)), @enumFromInt(state));
}

test "once callbacks" {
    var now = Job{};
    try probe.submit(0, &now, jobDone);
    try expect(now.calls.load(.seq_cst) == 1 and now.state == .done);

    var later = Job{};
    var cancelled = Job{};
    var refused = Job{};
    try probe.submit(1, &later, jobDone);
    try probe.submit(3, &cancelled, jobDone);
    try expectError(error.Bad, probe.submit(-1, &refused, jobDone));
    try expect(later.calls.load(.seq_cst) == 0);
    probe.jobCancel(3);
    probe.jobsRun();
    probe.jobsRun();
    try expect(later.calls.load(.seq_cst) == 1 and later.state == .done);
    try expect(cancelled.calls.load(.seq_cst) == 1 and cancelled.state == .cancelled);
    try expect(refused.calls.load(.seq_cst) == 0);

    const pool = probe.poolNative();
    var direct = Batch{};
    var pooled = Batch{};
    probe.forEach(100, &direct, batchBody, batchDone);
    pool.forEach(100, .{ .context = @ptrCast(&pooled), .function = &bodyRaw }, .{ .context = @ptrCast(&pooled), .function = &batchDoneRaw });
    var posted = Job{};
    try pool.submit(2, .{ .context = @ptrCast(&posted), .function = &jobDoneRaw });
    probe.jobsWait();
    for ([_]*Batch{ &direct, &pooled }) |batch| {
        try expect(batch.items.load(.seq_cst) == 100 and batch.finished.load(.seq_cst) == 1);
        try expect(batch.late.load(.seq_cst) == 0);
    }
    try expect(posted.calls.load(.seq_cst) == 1);
}

test "sizes" {
    var sheet = std.mem.zeroes(probe.Sheet);
    sheet.one.value = 5;
    var one = std.mem.zeroes(probe.Sized);
    one.value = 5;
    try expect(probe.sheetSum(&sheet) == 32893);
    try expect(probe.sizedValue(one) == 805);
    try expect(probe.sizedOr(&one) == 805 and probe.sizedOr(null) == -1);
    try expect(sheet.bytes == 0 and sheet.one.size == 0 and one.size == 0);
    var written: probe.Sized = undefined;
    probe.sizedWrite(&written);
    try expect(written.size == 77 and probe.sizedGiven().size == 99);
}

test "views of pointers" {
    const rows: []const *const probe.Row = probe.rowList();
    try expect(rows.len == 3 and rows[1].key == 20);
    try expect(probe.rowNone().len == 0 and probe.rowFirst(2)[0].key == 10);
    var filled: []const *const probe.Row = undefined;
    probe.rowFill(&filled);
    try expect(filled.len == 2 and filled[1].key == 20);
    try expect((try probe.rowQuery(0))[2].key == 30);
    try expectError(error.Bad, probe.rowQuery(1));
    const open: []const *probe.Row = probe.rowWritable();
    open[1].key = 8;
    try expect(open.len == 2 and probe.rowWritable()[1].key == 8);
    const pegs: []const *probe.Peg = probe.pegList();
    pegs[0].key = 7;
    try expect(pegs.len == 2 and probe.pegList()[0].key == 7);
}
