const std = @import("std");
const flags = @import("flags.zig");

const expect = std.testing.expect;

fn invert(_: void, value: bool) bool {
    return !value;
}

test "bool crosses both ways" {
    try expect(flags.isEven(4) and !flags.isEven(3));
    try expect(flags.not(false) and !flags.not(true));
    try expect(flags.both(true, true) and !flags.both(true, false));
    try expect(flags.mask(true, false, true, false, false, true, false, true) == 165);
    const flipped = flags.flip(.{ .on = true, .tag = 9, .off = false });
    try expect(!flipped.on and flipped.tag == 9 and flipped.off);
    var set = false;
    flags.read(5, &set);
    try expect(set);
    try expect(flags.apply({}, invert, false) and !flags.apply({}, invert, true));
    const negator = flags.raw.fl_negator().?;
    try expect(flags.raw.fl_call(negator, false) and !flags.raw.fl_call(negator, true));
}
