typedef struct hooks_desc {
    void (*each)(void* user, int (*visit)(int value, void* data), void* data);
    void (*scan)(void* user, int (*)(int value, void* data), void* data);
    void* user;
} hooks_desc;

typedef struct hooks_pump {
    int size;
    void (*drain)(struct hooks_pump* self, int (*visit)(int value, void* data), void* data);
} hooks_pump;

void hooks_run(const hooks_desc* desc);
void hooks_start(hooks_pump* pump);
