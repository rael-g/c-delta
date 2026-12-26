typedef void (*mark_log)(const char* message, void* data);
typedef void (*mark_nested)(mark_log log, void* data);

void mark_shared(mark_log log, void* data);
void mark_own(mark_log log, void* data);
void mark_own_position(mark_log log, void* data);
void mark_nest(mark_nested nested, void* data);

typedef struct mark_desc {
    void (*run)(void* user, mark_log log, void* data);
    void (*nest)(void* user, mark_nested nested, void* data);
    void* user;
} mark_desc;
