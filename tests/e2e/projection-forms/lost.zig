const forms = @import("forms.zig");

test "a null C gave is a panic" {
    _ = try forms.vecLost();
}
