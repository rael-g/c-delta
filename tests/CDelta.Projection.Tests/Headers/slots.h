#include <stddef.h>

enum mode_kind { MODE_NONE = 0, MODE_FAST = 1 };
enum power_flags { POWER_ON = 1, POWER_HOT = 2 };
enum probe_status { PROBE_OK = 0, PROBE_FAIL = 1 };

struct gadget;
void gadget_release(struct gadget* gadget);

typedef struct hook_table {
    void (*fire)(void* context, int value);
} hook_table;

typedef struct view_table {
    int (*size)(struct view_table* self);
} view_table;

typedef struct rich_table {
    int (*sum)(struct rich_table* self, const int* items, size_t count);
    struct gadget* (*adopt)(struct rich_table* self, struct gadget* gadget);
    enum probe_status (*probe)(struct rich_table* self, struct gadget** made);
    void (*configure)(struct rich_table* self, enum mode_kind mode, unsigned flags, int level);
    void (*note)(struct rich_table* self, const char* text, const char* extra);
    void (*attach)(struct rich_table* self, const hook_table* hook, void* context);
    const view_table* (*view)(struct rich_table* self);
    int (*lookup)(struct rich_table* self, const char* key, int* found);
} rich_table;

typedef struct walk_table {
    int (*size)(struct walk_table* self);
    void (*labels)(struct walk_table* self, const char* names, size_t length);
    void (*each)(struct walk_table* self, int (*visit)(int value, void* user), void* user);
} walk_table;

typedef struct ragged_table {
    int (*get)(struct ragged_table* self);
    void* (*raw)(struct ragged_table* self);
} ragged_table;

int rich_run(rich_table* rich);
