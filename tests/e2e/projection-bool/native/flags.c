#include "flags.h"

bool fl_is_even(int32_t value) { return value % 2 == 0; }

bool fl_not(bool value) { return !value; }

int32_t fl_mask(bool b0, bool b1, bool b2, bool b3, bool b4, bool b5, bool b6, bool b7) {
    return b0 | b1 << 1 | b2 << 2 | b3 << 3 | b4 << 4 | b5 << 5 | b6 << 6 | b7 << 7;
}

fl_item fl_flip(fl_item item) {
    fl_item flipped = { !item.on, item.tag, !item.off };
    return flipped;
}

void fl_read(int32_t value, bool *out) { *out = value != 0; }

bool fl_apply(fl_predicate fn, void *user, bool value) { return fn(user, value); }

bool fl_call(fl_unary fn, bool value) { return fn(value); }

fl_unary fl_negator(void) { return fl_not; }
