/** @ann ghost: out */
typedef void (*unknown_name_fn)(int *value);

/** @ann 1: out */
typedef void (*unknown_position_fn)(int *value);

/** @ann value.inner: out */
typedef void (*unknown_nested_fn)(int *value);

/** @ann value: out */
typedef int not_a_function;

struct invalid {
    /** @ann ghost: out */
    void (*by_name)(int *value);
    /** @ann 1: out */
    void (*by_position)(int *value);
    /** @ann value: out */
    int not_a_slot;
};

/** @ann value: out */
struct commented {
    int value;
};
