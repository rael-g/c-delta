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

typedef struct cd_T_Gen_Frame cd_T_Gen_Frame;

typedef void (*cd_fn)(void);
typedef union { cd_fn fn; const void* up; } cd_slot;
typedef struct { cd_fn fn; void* ctx; uint64_t word; } cd_closure;

struct cd_T_Gen_Frame
{
    int32_t bias;
};

_Static_assert(sizeof(cd_T_Gen_Frame) == 4, "layout of Gen.Frame");
_Static_assert(_Alignof(cd_T_Gen_Frame) == 4, "layout of Gen.Frame");
_Static_assert(offsetof(cd_T_Gen_Frame, bias) == 0, "layout of Gen.Frame.bias");

static int32_t cd_Gen_AddBias(void*, uint64_t, int32_t);
static int32_t cd_Gen_Apply(cd_closure, int32_t);
static int32_t cd_Gen_Main(void);
int main(int, char**);

static int32_t cd_Gen_AddBias(void* cd_context, uint64_t word CD_UNUSED, int32_t x)
{
    cd_T_Gen_Frame* ctx = (cd_T_Gen_Frame*)cd_context;
    int32_t r;
    if (__builtin_expect(__builtin_add_overflow((*ctx).bias, x, &r), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Closures.cs", 2);
    return r;
}

static int32_t cd_Gen_Apply(cd_closure f, int32_t v)
{
    int32_t r;
    bool t3;
    bool t4;
    t3 = (f).fn == 0;
    t4 = !t3;
    if (__builtin_expect(!(t4), 0)) cd_panic((const uint8_t*)"null call", 9, "Closures.cs", 3);
    r = ((int32_t (*)(void*, uint64_t, int32_t))f.fn)(f.ctx, f.word, v);
    return r;
}

static int32_t cd_Gen_Main(void)
{
    cd_T_Gen_Frame frame;
    cd_T_Gen_Frame* p;
    cd_closure c;
    int32_t r;
    frame = (cd_T_Gen_Frame){ .bias = ((int32_t)40) };
    p = &frame;
    c = (cd_closure){ (cd_fn)cd_Gen_AddBias, (void*)p, 0 };
    r = cd_Gen_Apply(c, ((int32_t)2));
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
