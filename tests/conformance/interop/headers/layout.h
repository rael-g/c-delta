#ifndef LAYOUT_H
#define LAYOUT_H

#include <stddef.h>

struct record { int id; long long total; };

#define FIELD_SIZE(name) sizeof(((struct record*)0)->name)
#define ADD_FIELD(value, name) ((value).name + 1)

#endif
