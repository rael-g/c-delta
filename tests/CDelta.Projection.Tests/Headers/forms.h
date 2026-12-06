typedef int (*visit_fn)(void* user, int value);

int visit_all(int first, int last, visit_fn visit, void* user);
void each_value(int first, int last, void (*each)(int value, void* user), void* user);
int visit_text(int (*cb)(const char* text, void* user), void* user);
void scan_later(void (*cb)(void* user), void* user);

enum tag_kind { TAG_NONE = 0, TAG_CONFIG = 7 };
struct config { enum tag_kind kind; const void* next; int level; };
int configure(const struct config* config, int* applied);
int reconfigure(struct config* config);

struct buffer { void* data; void (*release)(void* data); };
struct buffer make_buffer(int size);

int visit_names(int (*cb)(const char** names, int count, void* user), void* user);
typedef void (*names_fn)(char** names, int count, void* user);
void each_names(names_fn each, void* user);
int open_with(int mode, const void* allocator);
