#ifndef ORBIT_TUNING_OPTIONS_H
#define ORBIT_TUNING_OPTIONS_H

#include <stddef.h>
#include <stdint.h>

#include "orbit/journal/severity.h"

typedef enum orbit_value_kind {
    ORBIT_VALUE_SWITCH = 0,
    ORBIT_VALUE_COUNT = 1,
    ORBIT_VALUE_RATIO = 2,
    ORBIT_VALUE_LABEL = 3
} orbit_value_kind;

typedef union orbit_value {
    int32_t as_switch;
    int64_t as_count;
    double as_ratio;
    const char* as_label;
} orbit_value;

typedef struct orbit_option {
    const char* key;
    orbit_value_kind kind;
    orbit_value value;
} orbit_option;

typedef struct orbit_options {
    const orbit_option* entries;
    size_t count;
} orbit_options;

/** Bounds a schedule is created with. */
typedef struct orbit_limits {
    size_t struct_size;
    uint32_t unit_capacity;
    int32_t strict;
    uint32_t channels;
    float slack_ratio;
    uint8_t reserved[8];
} orbit_limits;

/** Limits that suit a single station. */
orbit_limits orbit_limits_default(void);

#endif
