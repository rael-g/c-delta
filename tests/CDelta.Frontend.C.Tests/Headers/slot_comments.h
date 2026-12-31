/**
 * @ann name: borrowed(scope: call)
 * @ann 0: optional
 */
typedef void (*visit_fn)(void *user, const char *name);

/**
 * @param[out] made
 * @param[in,out] 2
 * @param[out] ghost
 * @ann label: text
 */
typedef void (*make_fn)(int *made, const char *label, int *count, void (*found)(void *user, const char *name));

struct table {
    /**
     * @param[out] total
     * @param[in,out] 2
     * @param[out] ghost
     * @ann label: text
     * @ann 3: bool
     * @ann optional
     */
    void (*add)(int *total, const char *label, int *count, int urgent);
    /**
     * @ann found.name: text
     * @ann found.1: borrowed(scope: call)
     */
    void (*visit)(void (*found)(void *user, const char *name), void *user);
    /** @ann count: inout */
    void (*unnamed_count)(int *p, int *count);
    /** @ann p0: out */
    void (*anonymous)(int *);
    make_fn make;
    /** @ann name: text */
    visit_fn each;
    /** @param[out] total */
    int ignored;
};

void walk(visit_fn found);
