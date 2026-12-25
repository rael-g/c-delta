#pragma once
#include <stdbool.h>
#include <stdint.h>

typedef struct fl_item {
    bool on;
    uint8_t tag;
    bool off;
} fl_item;

typedef bool (*fl_predicate)(void *user, bool value);
typedef bool (*fl_unary)(bool value);

bool fl_is_even(int32_t value);
bool fl_not(bool value);
int32_t fl_mask(bool b0, bool b1, bool b2, bool b3, bool b4, bool b5, bool b6, bool b7);
fl_item fl_flip(fl_item item);
void fl_read(int32_t value, bool *out);
bool fl_apply(fl_predicate fn, void *user, bool value);
bool fl_call(fl_unary fn, bool value);
fl_unary fl_negator(void);

static inline bool fl_both(bool left, bool right) { return left && right; }
