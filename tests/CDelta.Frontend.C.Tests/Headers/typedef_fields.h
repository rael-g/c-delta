typedef const char *t_text;
typedef int t_flag;
typedef void (*t_cb)(void *user, t_text name);
typedef void (*t_out_cb)(void *user, t_text *name, t_flag *ready);
typedef t_cb t_alias_cb;

typedef struct t_d {
    void *user;
    t_cb cb;
    t_out_cb out_cb;
    t_alias_cb alias_cb;
    void (*nest)(void *user, t_cb inner);
    void (*deep)(void (*found)(void *user, t_text name));
} t_d;

typedef void (*t_outer)(t_cb inner);
typedef void fn_t(void *user, t_text name);

struct t_e {
    t_outer outer;
    fn_t *pointed;
};

void take(t_cb cb, t_out_cb out_cb, void *user);
void inline_take(void (*cb)(void *user, t_text name), void (*)(t_text name, t_text *out), void *user);
void unnamed_take(t_cb, fn_t decayed);
