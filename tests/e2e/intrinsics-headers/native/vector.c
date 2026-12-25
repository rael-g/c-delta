#include "vector.h"

int sum4(int a, int b, int c, int d)
{
    __m128i values = _mm_set_epi32(a, b, c, d);
    values = _mm_add_epi32(values, _mm_srli_si128(values, 8));
    values = _mm_add_epi32(values, _mm_srli_si128(values, 4));
    return _mm_cvtsi128_si32(values);
}
