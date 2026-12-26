#include <stdint.h>
#include <stddef.h>
#include <stdbool.h>
#include <stdalign.h>
#include <stdnoreturn.h>

#if defined(__GNUC__) || defined(__clang__)
#define CD_UNUSED __attribute__((unused))
#else
#define CD_UNUSED
#endif

void cd_golden_libc_ignore_broken_pipe(void);

void cd_golden_libc_write_stderr(const uint8_t* bytes, size_t length);
noreturn void cd_golden_libc_abort(void);

static void cd_write_text(const char* text)
{
    size_t length = 0;
    while (text[length] != 0)
    {
        length++;
    }

    cd_golden_libc_write_stderr((const uint8_t*)text, length);
}

static void cd_write_int(int32_t value)
{
    char digits[16];
    int position = 16;
    uint32_t magnitude = value < 0 ? 0u - (uint32_t)value : (uint32_t)value;
    do
    {
        digits[--position] = (char)('0' + magnitude % 10u);
        magnitude /= 10u;
    } while (magnitude != 0);
    if (value < 0)
    {
        digits[--position] = '-';
    }

    cd_golden_libc_write_stderr((const uint8_t*)(digits + position), (size_t)(16 - position));
}

static noreturn void cd_default_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
{
    cd_write_text("panic: ");
    cd_golden_libc_write_stderr(msg, (size_t)msg_len);
    cd_write_text("\n");
    if (line != 0)
    {
        cd_write_text("  at ");
        cd_write_text(file);
        cd_write_text(":");
        cd_write_int(line);
        cd_write_text("\n");
    }

    cd_golden_libc_abort();
}

static noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
{
    cd_default_panic(msg, msg_len, file, line);
}

typedef struct cd_T_Gen_A cd_T_Gen_A;
typedef struct cd_T_Gen_B cd_T_Gen_B;

typedef struct cd_T_union_Gen_U__f053f90c cd_T_union_Gen_U__f053f90c;

struct cd_T_Gen_A
{
    int32_t x;
};

struct cd_T_Gen_B
{
    int64_t y;
};

struct cd_T_union_Gen_U__f053f90c { uint8_t tag; union { cd_T_Gen_A m0; cd_T_Gen_B m1; } payload; };
_Static_assert(sizeof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(_Alignof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(offsetof(cd_T_Gen_A, x) == 0, "layout of Gen.A.x");
_Static_assert(sizeof(cd_T_Gen_B) == 8, "layout of Gen.B");
_Static_assert(_Alignof(cd_T_Gen_B) == 8, "layout of Gen.B");
_Static_assert(offsetof(cd_T_Gen_B, y) == 0, "layout of Gen.B.y");

static int32_t cd_Gen_AGet(cd_T_Gen_A*, int32_t);
static int32_t cd_Gen_BGet(cd_T_Gen_B*, int32_t);
static int32_t cd_Gen_Main(void);
int main(int, char**);
static int32_t cd_union_x3Aunion_x20Gen_U_x3A0(cd_T_union_Gen_U__f053f90c*, int32_t);

static int32_t cd_Gen_AGet(cd_T_Gen_A* this, int32_t n)
{
    int32_t r;
    if (__builtin_expect(__builtin_add_overflow((*this).x, n, &r), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Shapes.cs", 6);
    return r;
}

static int32_t cd_Gen_BGet(cd_T_Gen_B* this, int32_t n)
{
    int32_t w;
    int32_t r;
    w = (int32_t)(*this).y;
    if (__builtin_expect(__builtin_add_overflow(w, n, &r), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Shapes.cs", 7);
    return r;
}

static int32_t cd_Gen_Main(void)
{
    cd_T_Gen_A a;
    cd_T_Gen_B b;
    cd_T_union_Gen_U__f053f90c u;
    cd_T_union_Gen_U__f053f90c v;
    cd_T_union_Gen_U__f053f90c* pu;
    cd_T_union_Gen_U__f053f90c* pv;
    int32_t first;
    int32_t second;
    int32_t sum;
    a = (cd_T_Gen_A){ .x = ((int32_t)30) };
    u = (cd_T_union_Gen_U__f053f90c){ .tag = 1, .payload = { .m0 = a } };
    b = (cd_T_Gen_B){ .y = ((int64_t)10) };
    v = (cd_T_union_Gen_U__f053f90c){ .tag = 2, .payload = { .m1 = b } };
    pu = &u;
    pv = &v;
    first = cd_union_x3Aunion_x20Gen_U_x3A0(pu, ((int32_t)1));
    second = cd_union_x3Aunion_x20Gen_U_x3A0(pv, ((int32_t)1));
    if (__builtin_expect(__builtin_add_overflow(first, second, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Shapes.cs", 4);
    return sum;
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_golden_libc_ignore_broken_pipe();
    t2 = cd_Gen_Main();
    t3 = (int)t2;
    return t3;
}

static int32_t cd_union_x3Aunion_x20Gen_U_x3A0(cd_T_union_Gen_U__f053f90c* this, int32_t a0)
{
    uint32_t t2;
    cd_T_Gen_A* t3;
    int32_t t4;
    cd_T_Gen_B* t5;
    int32_t t6;
    t2 = (uint32_t)(*this).tag;
    switch (t2) { case ((uint32_t)1u): goto bb1; case ((uint32_t)2u): goto bb2; default: goto bb3; }
bb1:
    t3 = &(*this).payload.m0;
    t4 = cd_Gen_AGet(t3, a0);
    return t4;
bb2:
    t5 = &(*this).payload.m1;
    t6 = cd_Gen_BGet(t5, a0);
    return t6;
bb3:
    if (__builtin_expect(!(false), 0)) cd_panic((const uint8_t*)"null call", 9, "<unknown>", 0);
    cd_panic((const uint8_t*)"reached unreachable code", 24, "<unknown>", 0);
}
