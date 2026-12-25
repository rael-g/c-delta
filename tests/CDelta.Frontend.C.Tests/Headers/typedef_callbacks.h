typedef void (*flag_fn)(void *user, int *out);

struct holder {
    flag_fn run;
    void *user;
};

struct nested {
    void (*wrap)(void *user, flag_fn inner);
};

void use_flag(flag_fn run, void *user);

typedef const char *label_text;

struct relabeler {
    void (*relabel)(struct relabeler *self, label_text *field, label_text *other);
};

void relabel(label_text *field, label_text *other);
