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

void cd_geometry_libc_write_stderr(const uint8_t* bytes, size_t length);
noreturn void cd_geometry_libc_abort(void);

static void cd_write_text(const char* text)
{
    size_t length = 0;
    while (text[length] != 0)
    {
        length++;
    }

    cd_geometry_libc_write_stderr((const uint8_t*)text, length);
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

    cd_geometry_libc_write_stderr((const uint8_t*)(digits + position), (size_t)(16 - position));
}

static noreturn void cd_default_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
{
    cd_write_text("panic: ");
    cd_geometry_libc_write_stderr(msg, (size_t)msg_len);
    cd_write_text("\n");
    if (line != 0)
    {
        cd_write_text("  at ");
        cd_write_text(file);
        cd_write_text(":");
        cd_write_int(line);
        cd_write_text("\n");
    }

    cd_geometry_libc_abort();
}

static noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
{
    cd_default_panic(msg, msg_len, file, line);
}

typedef struct geo_point geo_point;

typedef uint8_t geo_mode;

typedef struct { const uint8_t* ptr; int32_t len; } cd_T_slice_const_uint8_t;

typedef int32_t (*cd_T_fn_2)(int32_t);

struct geo_point
{
    int32_t x;
    int32_t y;
};

_Static_assert(sizeof(geo_point) == 8, "layout of Geo.Point");
_Static_assert(_Alignof(geo_point) == 4, "layout of Geo.Point");
_Static_assert(offsetof(geo_point, x) == 0, "layout of Geo.Point.x");
_Static_assert(offsetof(geo_point, y) == 4, "layout of Geo.Point.y");

int32_t geo_add(int32_t, int32_t);
bool geo_apply(cd_T_fn_2, const uint8_t*, int64_t);
geo_point geo_move(geo_point, geo_mode);

int32_t geo_limit = ((int32_t)7);

int32_t geo_add(int32_t a, int32_t b)
{
    int32_t sum;
    if (__builtin_expect(__builtin_add_overflow(a, b, &sum), 0)) cd_panic((const uint8_t*)"integer overflow", 16, "Geometry.cs", 1);
    return sum;
}

bool geo_apply(cd_T_fn_2 callback CD_UNUSED, const uint8_t* text CD_UNUSED, int64_t value CD_UNUSED)
{
    return true;
}

geo_point geo_move(geo_point p, geo_mode mode CD_UNUSED)
{
    return p;
}
