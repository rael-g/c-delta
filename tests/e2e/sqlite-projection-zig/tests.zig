const std = @import("std");
const sqlite = @import("sqlite.zig");

const expect = std.testing.expect;
const expectEqual = std.testing.expectEqual;
const expectError = std.testing.expectError;

const total = 42;

const Rows = struct {
    count: usize = 0,
    last: [32]u8 = @splat(0),
    length: usize = 0,
    wanted: bool = true,
};

fn keepRow(rows: *Rows, values: []const ?[*:0]const u8, names: []const ?[*:0]const u8) bool {
    rows.count += 1;
    const text = std.fmt.bufPrint(&rows.last, "{s}={s}", .{ names[0].?, values[0].? }) catch "";
    rows.length = text.len;
    return rows.wanted;
}

test "every declaration compiles" {
    std.testing.refAllDecls(sqlite);
    std.testing.refAllDecls(sqlite.Database);
    std.testing.refAllDecls(sqlite.Statement);
}

test "exec, step and errors" {
    var rows = Rows{};
    var database = try sqlite.open(":memory:");
    defer database.deinit();
    try database.exec("CREATE TABLE numbers (value INTEGER)", &rows, keepRow);
    try database.exec("INSERT INTO numbers VALUES (10), (20), (12)", &rows, keepRow);
    try database.exec("SELECT value FROM numbers", &rows, keepRow);
    try expectEqual(3, rows.count);
    try std.testing.expectEqualStrings("value=12", rows.last[0..rows.length]);

    try expectError(error.Error, database.exec("NOT VALID SQL", &rows, keepRow));
    try expect(std.mem.indexOf(u8, database.errmsg(), "syntax error") != null);

    var stopped = Rows{ .wanted = false };
    try expectError(error.Abort, database.exec("SELECT value FROM numbers", &stopped, keepRow));
    try expectEqual(1, stopped.count);

    var statement: sqlite.Statement = undefined;
    const query = "SELECT value FROM numbers";
    const prepared = sqlite.raw.sqlite3_prepare_v2(
        database.handle,
        query,
        -1,
        @ptrCast(&statement.handle),
        null,
    );
    try expectEqual(sqlite.ok, prepared);

    var sum: c_int = 0;
    while (try statement.step() == .row) {
        sum += statement.columnInt(0);
    }

    try statement.close();
    try expectEqual(total, sum);
    try expect(std.mem.startsWith(u8, sqlite.libversion(), "3"));
}
