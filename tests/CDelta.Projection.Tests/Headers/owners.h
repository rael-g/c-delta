#pragma once
typedef enum ow_status { OW_OK, OW_BAD } ow_status;
typedef struct ow_pix { int w; } ow_pix;
typedef struct ow_alpha {
    ow_pix *(*take)(struct ow_alpha *self);
    void (*drop)(struct ow_alpha *self, ow_pix *pix);
} ow_alpha;
typedef struct ow_beta {
    ow_pix *(*take)(struct ow_beta *self);
    ow_status (*drop)(struct ow_beta *self, ow_pix *pix);
} ow_beta;
void ow_watch(ow_alpha *alpha, ow_beta *beta);
void ow_show(ow_pix *pix);
ow_pix *ow_make(void);
void ow_free(ow_pix *pix);
