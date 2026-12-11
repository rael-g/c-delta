int text_each(void (*sink)(const char* message, const char* tag, int level, void* user), void* user);
int text_bare(void (*sink)(const char* message, int level, void* user), void* user);
