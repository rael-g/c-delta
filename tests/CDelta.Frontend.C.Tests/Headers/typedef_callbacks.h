typedef void (*flag_fn)(void *user, int *out);

struct holder {
    flag_fn run;
    void *user;
};

struct nested {
    void (*wrap)(void *user, flag_fn inner);
};

void use_flag(flag_fn run, void *user);
