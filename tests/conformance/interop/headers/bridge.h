#ifndef BRIDGE_H
#define BRIDGE_H

struct bridge_point { int x; int y; };

struct bridge
{
    char letter;
    int count;
    struct bridge_point points[3];
};

static inline int bridge_sum(const struct bridge* value)
{
    return value->letter + value->count + value->points[0].x + value->points[1].y + value->points[2].x;
}

#endif
