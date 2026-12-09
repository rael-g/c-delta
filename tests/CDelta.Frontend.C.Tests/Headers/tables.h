typedef struct self_table {
    int (*get)(struct self_table* self);
    void (*put)(struct self_table* self, int value);
    unsigned long size;
} self_table;

typedef struct context_table {
    void (*notify)(void* context, int value);
} context_table;

typedef struct object_table {
    int (*read)(void* object);
} object_table;

typedef struct plain_table {
    int (*call)(int value);
} plain_table;

/**
 * A table declared by its doc tag.
 * @ann table(self: self)
 */
struct tagged_table {
    int (*call)(struct tagged_table* self, int value);
};

typedef struct named_table {
    int (*sum)(struct named_table* self, const int* items, unsigned long count);
} named_table;
