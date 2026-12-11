#include <stddef.h>

enum st_mode { ST_A = 0, ST_B = 1 };

typedef struct st_item {
    int id;
    enum st_mode mode;
    const char* name;
} st_item;

typedef struct st_list {
    const int* items;
    size_t count;
    int visible;
    int secret;
    st_item first;
    char label[8];
} st_list;

typedef struct st_raw { void* data; } st_raw;
typedef struct st_wrap { st_raw inner; int n; } st_wrap;
typedef struct st_bits { unsigned a : 3; unsigned b : 5; } st_bits;
typedef struct __attribute__((packed)) st_packed { char c; int i; } st_packed;

int st_use_item(const st_item* item);
int st_use_list(const st_list* list);
int st_use_raw(const st_raw* data);
int st_use_wrap(const st_wrap* wrap);
int st_use_bits(const st_bits* bits);
int st_use_packed(const st_packed* packed);
