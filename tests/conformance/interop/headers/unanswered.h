#pragma once

/** @ann table(self: self) */
struct unanswered {
    /** @ann text */
    const char *(*name)(struct unanswered *self);
    int (*get)(struct unanswered *self);
};
