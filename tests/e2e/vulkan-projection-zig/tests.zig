const std = @import("std");
const vulkan = @import("vulkan.zig");

const expect = std.testing.expect;
const expectEqual = std.testing.expectEqual;

const first_version = 1 << 22;
const room = 512;

test "every declaration compiles" {
    std.testing.refAllDecls(vulkan);
    std.testing.refAllDecls(vulkan.Instance);
}

test "instance version and extensions" {
    var version: u32 = 0;
    try expectEqual(vulkan.ResultCode.success, vulkan.enumerateInstanceVersion(&version));
    try expect(version >= first_version);

    const count = vulkan.enumerateInstanceExtensionPropertiesCount(null);
    try expect(count > 0 and count <= room);
    var properties: [room]vulkan.ExtensionProperties = undefined;
    const filled = vulkan.enumerateInstanceExtensionProperties(null, properties[0..count]);
    try expectEqual(count, filled.len);
    for (filled) |extension| {
        try expect(extension.extension_name[0] != 0 and extension.spec_version != 0);
    }

    const queues = vulkan.QueueFlagBits{ .graphics_bit = true, .compute_bit = true };
    try expectEqual(3, @as(u32, @bitCast(queues)));
    try expect(vulkan.ResultCode.error_fragmentation_ext == .error_fragmentation);
}
