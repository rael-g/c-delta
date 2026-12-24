typedef struct registry_shape registry_shape;

struct registry_shape {
    int (*area)(registry_shape* self);
};

typedef struct registry_source_table {
    int (*read)(void* object);
} registry_source_table;

typedef struct registry_source {
    const registry_source_table* table;
} registry_source;

typedef enum registry_status { REGISTRY_OK = 0, REGISTRY_MISSING = 1 } registry_status;

typedef struct registry_box {
    int count;
    void* (*find)(struct registry_box* self, const char* name);
} registry_box;

void* registry_get(const char* name);
void* registry_must(const char* name);
void registry_put(const char* name, void* table);
void registry_load(const char* name, void** out);
registry_status registry_find(const char* name, void** out);
void registry_mixed(void* value, void* table);
