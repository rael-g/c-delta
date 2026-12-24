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

typedef struct cd_T_Data_Vec2 cd_T_Data_Vec2;

struct cd_T_Data_Vec2
{
    int32_t X;
    int32_t Y;
};

typedef struct { int32_t e[4]; } cd_T_array_4_int32_t;
_Static_assert(sizeof(cd_T_Data_Vec2) == 8, "layout of Data.Vec2");
_Static_assert(_Alignof(cd_T_Data_Vec2) == 4, "layout of Data.Vec2");
_Static_assert(offsetof(cd_T_Data_Vec2, X) == 0, "layout of Data.Vec2.X");
_Static_assert(offsetof(cd_T_Data_Vec2, Y) == 4, "layout of Data.Vec2.Y");

static int32_t cd_Data_Main(void);
int main(int, char**);

static int32_t cd_Data_Counter = ((int32_t)5);
static cd_T_array_4_int32_t cd_Data_Table = { { ((int32_t)1), ((int32_t)2), ((int32_t)3), ((int32_t)4) } };

static int32_t cd_Data_Main(void)
{
    cd_T_Data_Vec2 v;
    cd_T_Data_Vec2* p;
    int32_t t2;
    int32_t t3;
    int32_t t4;
    int32_t t5;
    intptr_t t6 CD_UNUSED;
    int32_t t7;
    cd_T_Data_Vec2* t8;
    bool t9;
    bool t10;
    uintptr_t t11;
    bool t12;
    v = (cd_T_Data_Vec2){ .X = ((int32_t)3), .Y = ((int32_t)4) };
    p = ((cd_T_Data_Vec2*)0);
    t9 = (p != ((cd_T_Data_Vec2*)0));
    if (__builtin_expect(!(t9), 0)) cd_panic((const uint8_t*)"null pointer dereference", 24, "Data.cs", 7);
    t2 = (*p).X;
    if (__builtin_expect(__builtin_add_overflow(t2, ((int32_t)1), &t2), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Data.cs", 7);
    t10 = (p != ((cd_T_Data_Vec2*)0));
    if (__builtin_expect(!(t10), 0)) cd_panic((const uint8_t*)"null pointer dereference", 24, "Data.cs", 7);
    (*p).X = t2;
    t11 = (uintptr_t)((int32_t)0);
    t12 = (t11 < ((uintptr_t)4u));
    if (__builtin_expect(!(t12), 0)) cd_panic((const uint8_t*)"index out of bounds", 19, "Data.cs", 7);
    t4 = cd_Data_Table.e[((int32_t)0)];
    t5 = ((int32_t)4);
    t8 = &v;
    t6 = ((intptr_t)0);
    t8 = (cd_T_Data_Vec2*)(t8 + ((intptr_t)0));
    t7 = v.Y;
    if (__builtin_expect(__builtin_add_overflow(t2, t7, &t3), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Data.cs", 7);
    if (__builtin_expect(__builtin_add_overflow(t3, t4, &t3), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Data.cs", 7);
    if (__builtin_expect(__builtin_add_overflow(t3, cd_Data_Counter, &t3), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Data.cs", 7);
    if (__builtin_expect(__builtin_add_overflow(t3, t5, &t3), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Data.cs", 7);
    return t3;
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_golden_libc_ignore_broken_pipe();
    t2 = cd_Data_Main();
    t3 = (int)t2;
    return t3;
}
