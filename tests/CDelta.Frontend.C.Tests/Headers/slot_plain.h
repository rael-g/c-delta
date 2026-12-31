typedef void (*visit_fn)(void *user, const char *name);

typedef void (*make_fn)(int *made, const char *label, int *count, void (*found)(void *user, const char *name));

struct table {
    void (*add)(int *total, const char *label, int *count, int urgent);
    void (*visit)(void (*found)(void *user, const char *name), void *user);
    void (*unnamed_count)(int *p, int *count);
    void (*anonymous)(int *);
    make_fn make;
    visit_fn each;
    int ignored;
};

void walk(visit_fn found);
