const std = @import("std");
const jobs = @import("jobs.zig");
const raw = @import("jobs.raw.zig");

const expectEqual = std.testing.expectEqual;

const Worker = extern struct {
    table: raw.job_table,
    calls: i32 = 0,

    pub fn weigh(self: *Worker, value: i32) i32 {
        self.calls += 1;
        return value * 2;
    }

    pub fn last(self: *Worker, value: i32) i32 {
        self.calls += 1;
        return value + 1;
    }
};

const Stepper = struct {
    calls: i32 = 0,

    pub fn run(self: *Stepper, value: i32) i32 {
        self.calls += 1;
        return value + 1;
    }
};

test "C sees null in the optional slots no implementation answers" {
    std.testing.refAllDecls(jobs);
    std.testing.refAllDecls(jobs.Jobs);
    var worker = Worker{ .table = jobs.Jobs.implement(Worker).* };
    const table: jobs.Jobs = .{ .ptr = &worker, .vtable = &worker.table };
    try expectEqual(42, jobs.drive(table));
    try expectEqual(2, worker.calls);

    var stepper = Stepper{};
    const hooks = std.mem.zeroes(jobs.Hooks).withUser(Stepper, &stepper);
    try expectEqual(42, jobs.run(&hooks));
    try expectEqual(1, stepper.calls);
}
