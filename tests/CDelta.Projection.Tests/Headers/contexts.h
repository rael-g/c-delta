typedef struct node_ctx {
    int tick;
} node_ctx;

typedef struct node_desc {
    const char* name;
    int (*update)(void* user, node_ctx* ctx, int dt);
    void (*finish)(void* user);
    void* user;
} node_desc;

int node_run(const node_desc* desc, node_ctx* ctx);

typedef struct node_handler {
    const char* signal;
    void (*on)(void* user, int value);
} node_handler;

typedef struct node_group {
    const char* name;
    void* user;
    const node_handler* handlers;
    int handler_count;
    int (*boot)(void* user);
} node_group;

int node_group_boot(const node_group* type);
