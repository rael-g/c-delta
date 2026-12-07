typedef struct vec2 { float x; float y; } vec2;
typedef union word { unsigned int bits; float value; } word;

void vec_fill(vec2 *items, int count);
int vec_sum(const vec2 *items, int count);
void vec_scale(vec2 *v, float factor);
void vec_origin(vec2 *result);
vec2 vec_add(vec2 a, vec2 b);
int vec_visit(int (*cb)(vec2 v, void *user), void *user);
vec2 vec_pick(vec2 (*cb)(void *user), void *user);
word vec_bits(word w);
void vec_swap(word *w);
