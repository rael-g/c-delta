typedef signed char int8_t;
typedef short int16_t;
typedef int int32_t;
typedef long int64_t;
typedef unsigned char uint8_t;
typedef unsigned short uint16_t;
typedef unsigned int uint32_t;
typedef unsigned long uint64_t;
typedef unsigned long size_t;
typedef long ptrdiff_t;

typedef uint64_t handle_t;
typedef uint64_t *handle_ptr;
typedef uint32_t (*counter_fn)(uint64_t seed);

struct widths {
    uint8_t a;
    uint64_t b;
    uint64_t list[4];
    const uint64_t *view;
    handle_t handle;
    handle_ptr pointer;
    uint64_t (*widen)(uint64_t value, int32_t *out);
    counter_fn counter;
};

uint64_t widths_sum(const uint64_t *values, size_t count, ptrdiff_t stride);
extern uint64_t widths_total;
extern const uint64_t widths_table[3];
