typedef struct ke_vec2 { float x; float y; } ke_vec2;

static inline ke_vec2 ke_add(ke_vec2 a, ke_vec2 b)
{
    ke_vec2 sum = { a.x + b.x, a.y + b.y };
    return sum;
}
