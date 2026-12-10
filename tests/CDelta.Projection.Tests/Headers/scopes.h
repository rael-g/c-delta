enum scope_status { SCOPE_OK = 0, SCOPE_FAIL = 1 };

typedef struct scope_view {
    int (*count)(struct scope_view* self);
    enum scope_status (*section)(struct scope_view* self, const char* name, struct scope_view** out_view);
} scope_view;

enum scope_status scope_open(scope_view* parent, const char* name, scope_view** out_view);
