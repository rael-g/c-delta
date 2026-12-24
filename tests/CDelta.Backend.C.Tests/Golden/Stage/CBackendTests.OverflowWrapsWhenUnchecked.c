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

static int32_t cd_Overflow_Program_Main(void);
int main(int, char**);

static int32_t cd_Overflow_Program_Main(void)
{
    int32_t t0 CD_UNUSED;
    t0 = ((int32_t)(-2147483647 - 1));
    return ((int32_t)(-2147483647 - 1));
}

int main(int argc CD_UNUSED, char** argv CD_UNUSED)
{
    int32_t t2;
    int t3;
    cd_golden_libc_ignore_broken_pipe();
    t2 = cd_Overflow_Program_Main();
    t3 = (int)t2;
    return t3;
}
