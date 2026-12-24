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

typedef struct { const uint8_t* ptr; int32_t len; } cd_T_slice_const_uint8_t;

static inline bool cd_text_eql(cd_T_slice_const_uint8_t a, cd_T_slice_const_uint8_t b)
{
    return a.len == b.len && (a.len == 0 || __builtin_memcmp(a.ptr, b.ptr, (size_t)a.len) == 0);
}

static inline int32_t cd_utf8_next(cd_T_slice_const_uint8_t s, int32_t* offset)
{
    int32_t at = *offset;
    uint32_t lead = s.ptr[at];
    int32_t more;
    uint32_t scalar;
    uint32_t minimum;
    if (lead < 0x80u)
    {
        *offset = at + 1;
        return (int32_t)lead;
    }
    else if (lead >= 0xC2u && lead <= 0xDFu)
    {
        more = 1;
        scalar = lead & 0x1Fu;
        minimum = 0x80u;
    }
    else if (lead >= 0xE0u && lead <= 0xEFu)
    {
        more = 2;
        scalar = lead & 0x0Fu;
        minimum = 0x800u;
    }
    else if (lead >= 0xF0u && lead <= 0xF4u)
    {
        more = 3;
        scalar = lead & 0x07u;
        minimum = 0x10000u;
    }
    else
    {
        *offset = at + 1;
        return 0xFFFD;
    }

    if (s.len - at <= more)
    {
        *offset = at + 1;
        return 0xFFFD;
    }

    for (int32_t k = 1; k <= more; k++)
    {
        uint32_t next = s.ptr[at + k];
        if ((next & 0xC0u) != 0x80u)
        {
            *offset = at + 1;
            return 0xFFFD;
        }

        scalar = (scalar << 6) | (next & 0x3Fu);
    }

    if (scalar < minimum || scalar > 0x10FFFFu || (scalar >= 0xD800u && scalar <= 0xDFFFu))
    {
        *offset = at + 1;
        return 0xFFFD;
    }

    *offset = at + more + 1;
    return (int32_t)scalar;
}

static int32_t cd_Text_Main(void);
int main(int, char**);

static int32_t cd_Text_Main(void)
{
    cd_T_slice_const_uint8_t text CD_UNUSED;
    int32_t offset;
    int32_t first;
    int32_t second;
    int32_t third CD_UNUSED;
    int32_t fourth CD_UNUSED;
    bool same CD_UNUSED;
    bool different CD_UNUSED;
    int32_t sum;
    int32_t* cursor CD_UNUSED;
    text = (cd_T_slice_const_uint8_t){ (const uint8_t*)"\377\303\251\342\202", 5 };
    offset = ((int32_t)0);
    cursor = &offset;
    first = cd_utf8_next(text, cursor);
    second = cd_utf8_next(text, cursor);
    third = cd_utf8_next(text, cursor);
    fourth = cd_utf8_next(text, cursor);
    same = cd_text_eql(text, (cd_T_slice_const_uint8_t){ (const uint8_t*)"\377\303\251\342\202", 5 });
    different = cd_text_eql(text, (cd_T_slice_const_uint8_t){ (const uint8_t*)"\377", 1 });
    if (__builtin_expect(__builtin_sub_overflow(first, ((int32_t)65533), &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Text.cs", 2);
    if (__builtin_expect(__builtin_add_overflow(sum, second, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Text.cs", 2);
    if (__builtin_expect(__builtin_add_overflow(sum, offset, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Text.cs", 2);
    return sum;
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_golden_libc_ignore_broken_pipe();
    t2 = cd_Text_Main();
    t3 = (int)t2;
    return t3;
}
