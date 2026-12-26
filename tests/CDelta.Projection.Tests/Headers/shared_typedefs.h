typedef int (*shared_step)(int value, void* data);
typedef void (*shared_log)(const char* message, void* data);
typedef void (*shared_note)(const char* message, void* data);

void shared_each(shared_step visit, void* data);
void shared_same(shared_step visit, void* data);
void shared_stop(shared_step visit, void* data);
void shared_all(shared_step visit, void* data);
void shared_say(shared_note note, void* data);
void shared_warn(shared_note note, void* data);

typedef struct shared_desc {
    void (*run)(void* user, shared_log log, void* data);
    void* user;
} shared_desc;

typedef struct shared_table {
    void (*tell)(struct shared_table* self, shared_log log, void* data);
} shared_table;

void shared_start(const shared_desc* desc);
void shared_use(shared_table* table);
