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

#if defined(_MSC_VER)
#include <malloc.h>
#define CD_ALLOCA_RAW(n) _alloca(n)
#else
#define CD_ALLOCA_RAW(n) __builtin_alloca(n)
#endif
#define cd_alloca(n, a) ((void*)(((uintptr_t)CD_ALLOCA_RAW((n) + (a) - 1) + (a) - 1) & ~(uintptr_t)((a) - 1)))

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

typedef struct { int32_t* ptr; int32_t len; } cd_T_slice_int32_t;

typedef struct { int32_t e[4]; } cd_T_array_4_int32_t;
typedef struct { int32_t value; bool has; } cd_T_optional_int32_t;

static int32_t cd_Slices_Main(void);
int main(int, char**);

static int32_t cd_Slices_Main(void)
{
    cd_T_array_4_int32_t buf;
    cd_T_slice_int32_t view;
    int32_t n;
    int32_t picked;
    cd_T_optional_int32_t opt;
    bool present CD_UNUSED;
    int32_t payload;
    int32_t* stack;
    int32_t* next;
    int32_t zero;
    int32_t sum;
    int32_t view_len CD_UNUSED;
    int32_t total;
    uintptr_t t13;
    uintptr_t t14;
    uintptr_t t15;
    bool t16;
    bool t17;
    bool t18;
    uintptr_t t19;
    int32_t t20;
    uintptr_t t21;
    bool t22;
    bool t23;
    bool t24;
    buf = (cd_T_array_4_int32_t){ { ((int32_t)10), ((int32_t)20), ((int32_t)30), ((int32_t)40) } };
    t13 = (uintptr_t)((int32_t)1);
    t14 = (uintptr_t)((int32_t)9);
    t15 = (uintptr_t)((int32_t)4);
    t16 = (t13 <= t14);
    t17 = (t14 <= t15);
    t18 = (bool)(t16 & t17);
    if (__builtin_expect(!(t18), 0)) cd_panic((const uint8_t*)"slice out of bounds", 19, "Slices.cs", 2);
    view = (cd_T_slice_int32_t){ ((int32_t)1) == 0 ? buf.e : buf.e + ((int32_t)1), (int32_t)(((int32_t)9) - ((int32_t)1)) };
    n = view.len;
    t19 = (uintptr_t)((int32_t)1);
    t20 = view.len;
    t21 = (uintptr_t)t20;
    t22 = (t19 < t21);
    if (__builtin_expect(!(t22), 0)) cd_panic((const uint8_t*)"index out of bounds", 19, "Slices.cs", 2);
    picked = view.ptr[((int32_t)1)];
    opt = (cd_T_optional_int32_t){ n, true };
    present = opt.has;
    t23 = opt.has;
    if (__builtin_expect(!(t23), 0)) cd_panic((const uint8_t*)"attempt to use null value", 25, "Slices.cs", 2);
    payload = opt.value;
    stack = (int32_t*)cd_alloca((size_t)(((uintptr_t)3u)) * sizeof(int32_t), _Alignof(int32_t));
    __builtin_memset(stack, 0, (size_t)(((uintptr_t)3u)) * sizeof(int32_t));
    next = (int32_t*)(stack + ((intptr_t)1));
    t24 = (next != ((int32_t*)0));
    if (__builtin_expect(!(t24), 0)) cd_panic((const uint8_t*)"null pointer dereference", 24, "Slices.cs", 2);
    zero = (*next);
    if (__builtin_expect(__builtin_add_overflow(picked, payload, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Slices.cs", 2);
    if (__builtin_expect(__builtin_add_overflow(sum, zero, &total), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Slices.cs", 2);
    return total;
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_golden_libc_ignore_broken_pipe();
    t2 = cd_Slices_Main();
    t3 = (int)t2;
    return t3;
}
