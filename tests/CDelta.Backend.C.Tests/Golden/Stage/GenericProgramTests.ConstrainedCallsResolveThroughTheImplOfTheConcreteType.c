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

struct cd_T_Gen_A
{
    int32_t x;
};

struct cd_T_Gen_B
{
    int32_t x;
};

_Static_assert(sizeof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(_Alignof(cd_T_Gen_A) == 4, "layout of Gen.A");
_Static_assert(offsetof(cd_T_Gen_A, x) == 0, "layout of Gen.A.x");
_Static_assert(sizeof(cd_T_Gen_B) == 4, "layout of Gen.B");
_Static_assert(_Alignof(cd_T_Gen_B) == 4, "layout of Gen.B");
_Static_assert(offsetof(cd_T_Gen_B, x) == 0, "layout of Gen.B.x");

static int32_t cd_Gen_AValue(void);
static int32_t cd_Gen_BValue(void);
static int32_t cd_Gen_Main(void);
static int32_t cd_Gen_Read_x3Cstruct_x20Gen_A_x3E(void);
static int32_t cd_Gen_Read_x3Cstruct_x20Gen_B_x3E(void);
int main(int, char**);

static int32_t cd_Gen_AValue(void)
{
    return ((int32_t)40);
}

static int32_t cd_Gen_BValue(void)
{
    return ((int32_t)2);
}

static int32_t cd_Gen_Main(void)
{
    int32_t a;
    int32_t b;
    int32_t sum;
    a = cd_Gen_Read_x3Cstruct_x20Gen_A_x3E();
    b = cd_Gen_Read_x3Cstruct_x20Gen_B_x3E();
    if (__builtin_expect(__builtin_add_overflow(a, b, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Constrained.cs", 7);
    return sum;
}

static int32_t cd_Gen_Read_x3Cstruct_x20Gen_A_x3E(void)
{
    int32_t r;
    r = cd_Gen_AValue();
    return r;
}

static int32_t cd_Gen_Read_x3Cstruct_x20Gen_B_x3E(void)
{
    int32_t r;
    r = cd_Gen_BValue();
    return r;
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
