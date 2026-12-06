#define LAYOUT_SMALL 7
#define LAYOUT_NEGATIVE (-12)
#define LAYOUT_UNSIGNED_BIG 0xFFFFFFFFu
#define LAYOUT_LONG_BIG 0x7FFFFFFFFFFFFFFFLL
#define LAYOUT_ULONG_BIG 0xFFFFFFFFFFFFFFFFull
#define LAYOUT_SHIFTED (1u << 31)
#define LAYOUT_SUM (LAYOUT_SMALL + 5)
#define LAYOUT_CHAR 'z'

struct bits {
    unsigned a : 3;
    unsigned b : 5;
    int c : 7;
    unsigned char d;
    unsigned long long e : 40;
    _Bool flag : 1;
    int : 0;
    short tail;
};

struct bit_padding {
    char head;
    int low : 4;
    int : 3;
    int high : 9;
};

#ifndef _WIN32
struct packed_bits {
    char c;
    int a : 4;
    int b : 30;
} __attribute__((packed));
#endif

struct anon_members {
    int tag;
    union {
        int i;
        float f;
    };
    struct {
        short x;
        short y;
        unsigned flags : 5;
    };
    char tail;
};

struct anon_deep {
    char first;
    union {
        struct {
            long long wide;
            struct {
                char a;
                short b;
            };
        };
        char bytes[24];
    };
};

struct named_anon {
    char tag;
    struct {
        char a;
        double d;
    } inner;
    union {
        short s;
        long long l;
    } overlay[2];
    struct {
        int k;
    } *link;
};

struct packed_rec {
    char c;
    int i;
    short s;
} __attribute__((packed));

struct aligned_rec {
    char c;
    _Alignas(16) int i;
};

struct aligned_attr {
    char c;
} __attribute__((aligned(32)));

struct packed_aligned {
    char c;
    int i;
} __attribute__((packed, aligned(8)));

struct field_packed {
    char c;
    int i __attribute__((packed));
    double d;
};

union plain_union {
    char c;
    long long l;
    double d;
    char bytes[11];
};

union aligned_union {
    char c;
    _Alignas(64) char big;
};

struct flexible {
    int count;
    short items[];
};

struct flexible_tail {
    char tag;
    double values[];
};

struct nested {
    struct bits b;
    union plain_union u;
    struct packed_rec p[2];
    struct flexible *fp;
    int (*callback)(int, void *);
    struct aligned_rec ar;
    long double ld;
};

typedef struct {
    char kind;
    long long value;
} typedef_anon;

typedef struct {
    short x;
    char y;
} typedef_small;

struct mixed_scalars {
    char c;
    short s;
    int i;
    long l;
    long long ll;
    float f;
    double d;
    void *p;
    unsigned char uc;
    unsigned long ul;
    _Bool b;
    char text[5];
};

enum signed_enum { SIGNED_NEG = -5, SIGNED_ZERO = 0, SIGNED_BIG = 100 };
enum unsigned_enum { UNSIGNED_TOP = 0xFFFFFFFFu, UNSIGNED_LOW = 1 };
enum wide_enum { WIDE_LOW = 1, WIDE_HIGH = 0x100000000LL };
enum { ANONYMOUS_ONE = 1, ANONYMOUS_TWO, ANONYMOUS_FOUR = 4 };
typedef enum { TYPEDEF_ENUM_A, TYPEDEF_ENUM_B = 0x40 } typedef_enum;

struct with_enum {
    enum signed_enum e;
    enum unsigned_enum u : 3;
    typedef_enum t;
};
