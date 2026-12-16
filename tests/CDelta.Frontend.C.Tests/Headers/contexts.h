typedef struct ctx_desc {
    int (*update)(int value, void* user);
    void (*finish)(void* user);
    void* user;
    int flags;
} ctx_desc;

int ctx_run(const ctx_desc* desc);
