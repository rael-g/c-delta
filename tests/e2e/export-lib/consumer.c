#include "geometry.h"

int main(void)
{
    Point origin = { 0, 0 };
    Point corner = { 3, 4 };
    Point doubled = geo_scale(corner, Fast);
    return geo_distance2(origin, corner) + Clamp(99, 0, 10) + geo_twice(3) - 1 + geo_limit + doubled.Y - 4 + (int)sizeof(Point) - 8;
}
