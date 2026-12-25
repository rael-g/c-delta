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

typedef int flag_word;

struct reader {
    void (*read)(struct reader *self, label_text *name, flag_word *ready, flag_word *untouched);
    void (*visit)(struct reader *self, void (*found)(void *user, label_text *name), void *user);
};

void read_all(label_text *name, flag_word *ready, label_text *kept);
