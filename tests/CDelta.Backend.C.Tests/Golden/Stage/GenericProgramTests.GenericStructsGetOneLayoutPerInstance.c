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

typedef struct cd_T_Boxes_Box_x3Ci32_x3E cd_T_Boxes_Box_x3Ci32_x3E;
typedef struct cd_T_Boxes_Box_x3Ci64_x3E cd_T_Boxes_Box_x3Ci64_x3E;

struct cd_T_Boxes_Box_x3Ci32_x3E
{
    int32_t value;
};

struct cd_T_Boxes_Box_x3Ci64_x3E
{
    int64_t value;
};

_Static_assert(sizeof(cd_T_Boxes_Box_x3Ci32_x3E) == 4, "layout of Boxes.Box<i32>");
_Static_assert(_Alignof(cd_T_Boxes_Box_x3Ci32_x3E) == 4, "layout of Boxes.Box<i32>");
_Static_assert(offsetof(cd_T_Boxes_Box_x3Ci32_x3E, value) == 0, "layout of Boxes.Box<i32>.value");
_Static_assert(sizeof(cd_T_Boxes_Box_x3Ci64_x3E) == 8, "layout of Boxes.Box<i64>");
_Static_assert(_Alignof(cd_T_Boxes_Box_x3Ci64_x3E) == 8, "layout of Boxes.Box<i64>");
_Static_assert(offsetof(cd_T_Boxes_Box_x3Ci64_x3E, value) == 0, "layout of Boxes.Box<i64>.value");

static int32_t cd_Boxes_Main(void);
static cd_T_Boxes_Box_x3Ci32_x3E cd_Boxes_Make_x3Ci32_x3E(int32_t);
static cd_T_Boxes_Box_x3Ci64_x3E cd_Boxes_Make_x3Ci64_x3E(int64_t);
int main(int, char**);

static int32_t cd_Boxes_Main(void)
{
    cd_T_Boxes_Box_x3Ci32_x3E small;
    cd_T_Boxes_Box_x3Ci64_x3E wide;
    int32_t narrowed;
    int32_t sum;
    small = cd_Boxes_Make_x3Ci32_x3E(((int32_t)30));
    wide = cd_Boxes_Make_x3Ci64_x3E(((int64_t)12));
    narrowed = (int32_t)wide.value;
    if (__builtin_expect(__builtin_add_overflow(small.value, narrowed, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Boxes.cs", 3);
    return sum;
}

static cd_T_Boxes_Box_x3Ci32_x3E cd_Boxes_Make_x3Ci32_x3E(int32_t v)
{
    cd_T_Boxes_Box_x3Ci32_x3E b;
    b = (cd_T_Boxes_Box_x3Ci32_x3E){ .value = v };
    return b;
}

static cd_T_Boxes_Box_x3Ci64_x3E cd_Boxes_Make_x3Ci64_x3E(int64_t v)
{
    cd_T_Boxes_Box_x3Ci64_x3E b;
    b = (cd_T_Boxes_Box_x3Ci64_x3E){ .value = v };
    return b;
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_golden_libc_ignore_broken_pipe();
    t2 = cd_Boxes_Main();
    t3 = (int)t2;
    return t3;
}
