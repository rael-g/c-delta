#include <stdint.h>
#include <stddef.h>
#include <stdbool.h>
#include <stdalign.h>
#include <stdnoreturn.h>

typedef struct cd_T_Holes cd_T_Holes;
typedef struct cd_T_Padded cd_T_Padded;
typedef struct cd_T_Reordered cd_T_Reordered;
typedef struct cd_T_Union cd_T_Union;

struct cd_T_Holes
{
    union
    {
        struct { int32_t A; };
        struct { uint8_t cd_pad1[8]; int32_t B; };
        _Alignas(4) uint8_t cd_align;
    };
};

struct cd_T_Padded
{
    union
    {
        struct
        {
            int32_t A;
        };
        uint8_t cd_min[20];
    };
};

struct cd_T_Reordered
{
    double B;
    int32_t D;
    int8_t A;
    int8_t C;
};

struct cd_T_Union
{
    union
    {
        struct { int32_t Int; };
        struct { double Real; };
        struct { int8_t Byte; };
        _Alignas(8) uint8_t cd_align;
    };
};

_Static_assert(sizeof(cd_T_Holes) == 12, "layout of Holes");
_Static_assert(_Alignof(cd_T_Holes) == 4, "layout of Holes");
_Static_assert(offsetof(cd_T_Holes, A) == 0, "layout of Holes.A");
_Static_assert(offsetof(cd_T_Holes, B) == 8, "layout of Holes.B");
_Static_assert(sizeof(cd_T_Padded) == 20, "layout of Padded");
_Static_assert(_Alignof(cd_T_Padded) == 4, "layout of Padded");
_Static_assert(offsetof(cd_T_Padded, A) == 0, "layout of Padded.A");
_Static_assert(sizeof(cd_T_Reordered) == 16, "layout of Reordered");
_Static_assert(_Alignof(cd_T_Reordered) == 8, "layout of Reordered");
_Static_assert(offsetof(cd_T_Reordered, A) == 12, "layout of Reordered.A");
_Static_assert(offsetof(cd_T_Reordered, B) == 0, "layout of Reordered.B");
_Static_assert(offsetof(cd_T_Reordered, C) == 13, "layout of Reordered.C");
_Static_assert(offsetof(cd_T_Reordered, D) == 8, "layout of Reordered.D");
_Static_assert(sizeof(cd_T_Union) == 8, "layout of Union");
_Static_assert(_Alignof(cd_T_Union) == 8, "layout of Union");
_Static_assert(offsetof(cd_T_Union, Int) == 0, "layout of Union.Int");
_Static_assert(offsetof(cd_T_Union, Real) == 0, "layout of Union.Real");
_Static_assert(offsetof(cd_T_Union, Byte) == 0, "layout of Union.Byte");

