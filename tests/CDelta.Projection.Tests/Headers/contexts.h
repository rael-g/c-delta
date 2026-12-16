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
