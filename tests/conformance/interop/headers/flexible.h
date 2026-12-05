#include <stddef.h>
#include <stdint.h>

struct packet {
    int32_t count;
    char tag;
    int32_t values[];
};

struct bytes {
    int64_t length;
    char kind;
    uint8_t data[];
};

static inline size_t packet_offset(void) { return offsetof(struct packet, values); }

static inline size_t bytes_offset(void) { return offsetof(struct bytes, data); }

static inline int32_t packet_sum(const struct packet* packet) {
    int32_t sum = 0;
    for (int32_t i = 0; i < packet->count; i++) sum += packet->values[i];
    return sum;
}

struct packet packet_copy(struct packet packet);
