#include <stdbool.h>

typedef struct flags {
    unsigned int ready : 1;
    unsigned int mode : 3;
    unsigned int filled : 30;
    int tail;
} flags;

struct offsets { int near : 5; int far : 27; };

struct wide { unsigned long long low : 40; unsigned long long high : 24; };

struct toggles { bool armed : 1; bool fired : 1; };

struct __attribute__((packed)) tight { char tag; int value; };

union either { int whole; float real; };

struct table { int cells[4]; const char* names[2]; bool on; };

extern int counter;
extern int window[3];

static inline int twice(int value) { return value * 2; }

static const int limit = 7;

bool is_ready(flags* value, bool strict);
void use(struct tight* tight, union either* either, struct table* table, struct toggles* toggles, struct wide* wide, struct offsets* offsets);
