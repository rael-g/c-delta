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
