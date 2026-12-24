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

void cd_shapes_libc_ignore_broken_pipe(void);

void cd_shapes_libc_write_stderr(const uint8_t* bytes, size_t length);
noreturn void cd_shapes_libc_abort(void);

static void cd_write_text(const char* text)
{
    size_t length = 0;
    while (text[length] != 0)
    {
        length++;
    }

    cd_shapes_libc_write_stderr((const uint8_t*)text, length);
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

    cd_shapes_libc_write_stderr((const uint8_t*)(digits + position), (size_t)(16 - position));
}

static noreturn void cd_default_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
{
    cd_write_text("panic: ");
    cd_shapes_libc_write_stderr(msg, (size_t)msg_len);
    cd_write_text("\n");
    if (line != 0)
    {
        cd_write_text("  at ");
        cd_write_text(file);
        cd_write_text(":");
        cd_write_int(line);
        cd_write_text("\n");
    }

    cd_shapes_libc_abort();
}

static noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
{
    cd_default_panic(msg, msg_len, file, line);
}

typedef struct cd_T_Gen_A cd_T_Gen_A;
typedef struct cd_T_Gen_B cd_T_Gen_B;

typedef int32_t cd_T_Gen_Color__60e9b1fb;

typedef struct cd_T_union_Gen_U__f053f90c cd_T_union_Gen_U__f053f90c;

typedef struct { const uint8_t* ptr; int32_t len; } cd_T_slice_const_uint8_t;
typedef struct { int32_t* ptr; int32_t len; } cd_T_slice_int32_t;

struct cd_T_Gen_A
{
    int32_t x;
};

struct cd_T_Gen_B
{
    int64_t y;
};

typedef struct { int32_t value; bool has; } cd_T_optional_int32_t;
struct cd_T_union_Gen_U__f053f90c { uint8_t tag; union { cd_T_Gen_A m0; cd_T_Gen_B m1; } payload; };
typedef struct { int32_t value; uint16_t err; } cd_T_result_int32_t;
typedef struct { int32_t e[2]; } cd_T_array_2_int32_t;
_Static_assert(sizeof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(_Alignof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(offsetof(cd_T_Gen_A, x) == 0, "layout of Gen.A.x");
_Static_assert(sizeof(cd_T_Gen_B) == 8, "layout of Gen.B");
_Static_assert(_Alignof(cd_T_Gen_B) == 8, "layout of Gen.B");
_Static_assert(offsetof(cd_T_Gen_B, y) == 0, "layout of Gen.B.y");

static int32_t cd_Gen_Main(void);
int main(int, char**);

#line 6 "$ROOT/Shapes.cs"
static int32_t cd_Gen_Main(void)
{
    cd_T_slice_const_uint8_t text CD_UNUSED;
    cd_T_slice_int32_t view CD_UNUSED;
    cd_T_optional_int32_t opt CD_UNUSED;
    cd_T_Gen_Color__60e9b1fb color CD_UNUSED;
    cd_T_union_Gen_U__f053f90c shape CD_UNUSED;
    cd_T_result_int32_t outcome CD_UNUSED;
    cd_T_array_2_int32_t buf;
    uintptr_t t7;
    uintptr_t t8;
    uintptr_t t9;
    bool t10;
    bool t11;
    bool t12;
#line 6 "$ROOT/Shapes.cs"
    text = (cd_T_slice_const_uint8_t){ (const uint8_t*)"hi", 2 };
#line 6 "$ROOT/Shapes.cs"
    buf = (cd_T_array_2_int32_t){ { ((int32_t)1), ((int32_t)2) } };
#line 6 "$ROOT/Shapes.cs"
    t7 = (uintptr_t)((int32_t)0);
#line 6 "$ROOT/Shapes.cs"
    t8 = (uintptr_t)((int32_t)2);
#line 6 "$ROOT/Shapes.cs"
    t9 = (uintptr_t)((int32_t)2);
#line 6 "$ROOT/Shapes.cs"
    t10 = (t7 <= t8);
#line 6 "$ROOT/Shapes.cs"
    t11 = (t8 <= t9);
#line 6 "$ROOT/Shapes.cs"
    t12 = (bool)(t10 & t11);
#line 6 "$ROOT/Shapes.cs"
    if (__builtin_expect(!(t12), 0)) cd_panic((const uint8_t*)"slice out of bounds", 19, "Shapes.cs", 6);
#line 6 "$ROOT/Shapes.cs"
    view = (cd_T_slice_int32_t){ ((int32_t)0) == 0 ? buf.e : buf.e + ((int32_t)0), (int32_t)(((int32_t)2) - ((int32_t)0)) };
#line 6 "$ROOT/Shapes.cs"
    opt = (cd_T_optional_int32_t){ ((int32_t)7), true };
#line 6 "$ROOT/Shapes.cs"
    color = ((cd_T_Gen_Color__60e9b1fb)1);
#line 6 "$ROOT/Shapes.cs"
    outcome = (cd_T_result_int32_t){ .err = ((uint16_t)1) };
#line 6 "$ROOT/Shapes.cs"
    return ((int32_t)0);
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_shapes_libc_ignore_broken_pipe();
    t2 = cd_Gen_Main();
    t3 = (int)t2;
    return t3;
}
