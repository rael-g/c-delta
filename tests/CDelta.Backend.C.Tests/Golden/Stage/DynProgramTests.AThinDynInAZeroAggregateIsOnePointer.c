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

typedef struct cd_T_Gen_Holder cd_T_Gen_Holder;

typedef void (*cd_fn)(void);
typedef union { cd_fn fn; const void* up; } cd_slot;
typedef struct { void* self; const cd_slot* table; } cd_dyn;

struct cd_T_Gen_Holder
{
    void* Table;
    int32_t Tag;
};

_Static_assert(sizeof(cd_T_Gen_Holder) == 16, "layout of Gen.Holder");
_Static_assert(_Alignof(cd_T_Gen_Holder) == 8, "layout of Gen.Holder");
_Static_assert(offsetof(cd_T_Gen_Holder, Table) == 0, "layout of Gen.Holder.Table");
_Static_assert(offsetof(cd_T_Gen_Holder, Tag) == 8, "layout of Gen.Holder.Tag");

static int32_t cd_Gen_Main(void);
int main(int, char**);

static cd_T_Gen_Holder cd_Gen_Zero = { .Table = 0, .Tag = ((int32_t)7) };

static int32_t cd_Gen_Main(void)
{
    return cd_Gen_Zero.Tag;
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
