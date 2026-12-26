typedef int (*visit_fn)(int value);
typedef void (*each_fn)(void* user, visit_fn visit);

struct walkers {
    void (*walk)(void* user, visit_fn visit);
    each_fn each;
    void (*literal)(int p0, int);
};

union either {
    void (*call)(visit_fn chosen);
    int none;
};

void walk_all(void (*log)(const char* message, void* data), void (*quiet)(int, void*), each_fn each, void* data);

struct nested {
    void (*tick)(void (*report)(int code, visit_fn again), void* data);
};
