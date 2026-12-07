struct assembly {
    void *state;
    int (*add_instance)(void *self, const char *name, unsigned count);
    int (*ping)(void *, const char *);
};

int run_assembly(struct assembly *target, void (*notify)(void *context, const char *text), void *context);
