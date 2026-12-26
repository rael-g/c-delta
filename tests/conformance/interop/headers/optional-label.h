#pragma once

/** @ann table(self: self) */
struct labelled {
    /**
     * @ann text
     * @ann optional
     */
    const char *(*label)(struct labelled *self);
    int (*get)(struct labelled *self);
};
