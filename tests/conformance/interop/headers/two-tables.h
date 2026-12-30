#pragma once

/** @ann table(self: self) */
struct two_first {
    int (*get)(struct two_first *self);
};

/** @ann table(self: self) */
struct two_second {
    int (*put)(struct two_second *self);
};

/** @ann table(object: object) */
struct two_object {
    int (*read)(void *object);
};

/** @ann table(context: ctx) */
struct two_field {
    /** @ann context(callback: write, index: 0, scope: owner) */
    void *ctx;
    void (*write)(void *ctx);
};

/** @ann table(context: context) */
struct two_context {
    void (*flush)(void *context);
};
