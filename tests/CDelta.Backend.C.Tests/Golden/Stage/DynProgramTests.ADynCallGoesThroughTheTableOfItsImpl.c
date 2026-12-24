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

typedef void (*cd_fn)(void);
typedef union { cd_fn fn; const void* up; } cd_slot;
typedef struct { void* self; const cd_slot* table; } cd_dyn;

struct cd_T_Gen_A
{
    int32_t x;
};

_Static_assert(sizeof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(_Alignof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(offsetof(cd_T_Gen_A, x) == 0, "layout of Gen.A.x");

static int32_t cd_Gen_AAdd(cd_T_Gen_A*, int32_t);
static int32_t cd_Gen_AGet(cd_T_Gen_A*);
static int32_t cd_Gen_Main(void);
static cd_dyn cd_Gen_Wrap_x3Cstruct_x20Gen_A_x3E(cd_T_Gen_A*);
int main(int, char**);

static const cd_slot cd_vtable_0[2];
static int32_t cd_dyn_0_0(void* self)
{
    return cd_Gen_AGet((cd_T_Gen_A*)self);
}
static int32_t cd_dyn_0_1(void* self, int32_t a0)
{
    return cd_Gen_AAdd((cd_T_Gen_A*)self, a0);
}
static const cd_slot cd_vtable_0[] = { { .fn = (cd_fn)cd_dyn_0_0 }, { .fn = (cd_fn)cd_dyn_0_1 } };

static int32_t cd_Gen_AAdd(cd_T_Gen_A* this CD_UNUSED, int32_t n)
{
    return n;
}

static int32_t cd_Gen_AGet(cd_T_Gen_A* this CD_UNUSED)
{
    return ((int32_t)40);
}

static int32_t cd_Gen_Main(void)
{
    cd_T_Gen_A a;
    cd_T_Gen_A* p;
    cd_dyn d;
    int32_t first;
    int32_t second;
    int32_t sum;
    bool t6;
    bool t7;
    bool t8;
    bool t9;
    p = &a;
    d = cd_Gen_Wrap_x3Cstruct_x20Gen_A_x3E(p);
    t6 = (d).table == 0;
    t7 = !t6;
    if (__builtin_expect(!(t7), 0)) cd_panic((const uint8_t*)"null call", 9, "Dyn.cs", 5);
    first = ((int32_t (*)(void*))d.table[0].fn)(d.self);
    t8 = (d).table == 0;
    t9 = !t8;
    if (__builtin_expect(!(t9), 0)) cd_panic((const uint8_t*)"null call", 9, "Dyn.cs", 5);
    second = ((int32_t (*)(void*, int32_t))d.table[1].fn)(d.self, ((int32_t)2));
    if (__builtin_expect(__builtin_add_overflow(first, second, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Dyn.cs", 5);
    return sum;
}

static cd_dyn cd_Gen_Wrap_x3Cstruct_x20Gen_A_x3E(cd_T_Gen_A* p)
{
    cd_dyn d;
    d = (cd_dyn){ (void*)p, cd_vtable_0 };
    return d;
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
