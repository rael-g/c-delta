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

static int32_t cd_Generic_Main(void);
static int32_t cd_Generic_Pick_x3Ci32_x3E(int32_t, int32_t);
static int64_t cd_Generic_Pick_x3Ci64_x3E(int64_t, int64_t);
static int32_t cd_Generic_Twice_x3Ci32_x3E(int32_t);
static int64_t cd_Generic_Twice_x3Ci64_x3E(int64_t);
int main(int, char**);

static int32_t cd_Generic_Main(void)
{
    int32_t small;
    int64_t wide;
    int32_t narrowed;
    int32_t sum;
    small = cd_Generic_Twice_x3Ci32_x3E(((int32_t)30));
    wide = cd_Generic_Twice_x3Ci64_x3E(((int64_t)12));
    narrowed = (int32_t)wide;
    if (__builtin_expect(__builtin_add_overflow(small, narrowed, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Generic.cs", 3);
    return sum;
}

static int32_t cd_Generic_Pick_x3Ci32_x3E(int32_t a CD_UNUSED, int32_t b)
{
    return b;
}

static int64_t cd_Generic_Pick_x3Ci64_x3E(int64_t a CD_UNUSED, int64_t b)
{
    return b;
}

static int32_t cd_Generic_Twice_x3Ci32_x3E(int32_t x)
{
    int32_t r;
    r = cd_Generic_Pick_x3Ci32_x3E(x, x);
    return r;
}

static int64_t cd_Generic_Twice_x3Ci64_x3E(int64_t x)
{
    int64_t r;
    r = cd_Generic_Pick_x3Ci64_x3E(x, x);
    return r;
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_golden_libc_ignore_broken_pipe();
    t2 = cd_Generic_Main();
    t3 = (int)t2;
    return t3;
}
