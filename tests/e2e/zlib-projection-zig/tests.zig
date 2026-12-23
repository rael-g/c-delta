const std = @import("std");
const zlib = @import("zlib.zig");

const expect = std.testing.expect;
const expectError = std.testing.expectError;

const size = 4096;
const capacity = 2 * size;
const period = 7;
const corrupt_byte = 0xff;

test "every declaration compiles" {
    std.testing.refAllDecls(zlib);
}

test "compress and uncompress" {
    var original: [size]u8 = undefined;
    for (&original, 0..) |*byte, i| {
        byte.* = @intCast(i % period);
    }

    var packed_bytes: [capacity]u8 = undefined;
    var restored: [size]u8 = undefined;
    const compressed = try zlib.compress(&packed_bytes, &original);
    try expect(zlib.compressBound(size) <= capacity and compressed.len < size);
    const inflated = try zlib.uncompress(&restored, compressed);
    try std.testing.expectEqualSlices(u8, &original, inflated);

    const corrupt: [period]u8 = @splat(corrupt_byte);
    try expectError(error.DataError, zlib.uncompress(&restored, &corrupt));
    try expect(std.mem.startsWith(u8, zlib.zlibVersion(), "1"));
}
