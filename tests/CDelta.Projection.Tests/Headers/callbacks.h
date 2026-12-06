typedef int (*visit_fn)(void* user, int value);

int visit_all(int first, int last, visit_fn visit, void* user);
void each_value(int first, int last, void (*each)(int value, void* user), void* user);
int visit_text(int (*cb)(const char* text, void* user), void* user);
void scan_later(void (*cb)(void* user), void* user);
