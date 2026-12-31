/** @ann found.name: text */
typedef void (*deep_fn)(void (*found)(void *user, const char *name));

struct deep {
    deep_fn run;
};
