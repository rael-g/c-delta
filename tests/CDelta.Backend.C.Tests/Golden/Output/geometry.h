#ifndef geometry_H
#define geometry_H

#include <stdint.h>
#include <stddef.h>
#include <stdbool.h>

#ifdef __cplusplus
extern "C" {
#endif

typedef uint8_t geo_mode;
enum { Fast = 0, Slow = 1 };

/* A point in the plane. */
typedef struct geo_point geo_point;

struct geo_point
{
    int32_t x;
    int32_t y;
};

_Static_assert(sizeof(geo_point) == 8, "layout of geo_point");

extern int32_t geo_limit;

/*
 * Adds two numbers.
 * Both are widened.
 */
int32_t geo_add(int32_t a, int32_t b);
bool geo_apply(int32_t (*callback)(int32_t), const uint8_t* text, int64_t value);
geo_point geo_move(geo_point p, geo_mode mode);

#ifdef __cplusplus
}
#endif

#endif
