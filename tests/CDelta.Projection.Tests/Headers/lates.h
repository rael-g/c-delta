typedef struct late late;

late* late_open(const char* name);
void late_close(late* handle);
int late_put(const char* text, late* handle);
int late_pair(late* first, late* second);
