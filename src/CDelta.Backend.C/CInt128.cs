namespace CDelta.Backend.C;

internal static class CInt128
{
    public const string Helpers = """
        static inline cd_u128 cd_u128_make(uint64_t lo, uint64_t hi) { cd_u128 r = { lo, hi }; return r; }
        static inline cd_u128 cd_u128_from_u64(uint64_t v) { return cd_u128_make(v, 0); }
        static inline cd_u128 cd_u128_from_i64(int64_t v) { return cd_u128_make((uint64_t)v, v < 0 ? UINT64_MAX : 0); }
        static inline cd_u128 cd_u128_and(cd_u128 a, cd_u128 b) { return cd_u128_make(a.lo & b.lo, a.hi & b.hi); }
        static inline cd_u128 cd_u128_or(cd_u128 a, cd_u128 b) { return cd_u128_make(a.lo | b.lo, a.hi | b.hi); }
        static inline cd_u128 cd_u128_xor(cd_u128 a, cd_u128 b) { return cd_u128_make(a.lo ^ b.lo, a.hi ^ b.hi); }
        static inline cd_u128 cd_u128_not(cd_u128 a) { return cd_u128_make(~a.lo, ~a.hi); }
        static inline cd_u128 cd_u128_add(cd_u128 a, cd_u128 b) { uint64_t lo = a.lo + b.lo; return cd_u128_make(lo, a.hi + b.hi + (lo < a.lo)); }
        static inline cd_u128 cd_u128_sub(cd_u128 a, cd_u128 b) { return cd_u128_make(a.lo - b.lo, a.hi - b.hi - (a.lo < b.lo)); }
        static inline int cd_u128_cmp(cd_u128 a, cd_u128 b) { if (a.hi != b.hi) return a.hi < b.hi ? -1 : 1; return a.lo < b.lo ? -1 : a.lo > b.lo; }

        static inline cd_u128 cd_u128_shl(cd_u128 a, uint32_t n)
        {
            if (n == 0) return a;
            if (n >= 64) return cd_u128_make(0, a.lo << (n - 64));
            return cd_u128_make(a.lo << n, (a.hi << n) | (a.lo >> (64 - n)));
        }

        static inline cd_u128 cd_u128_shr(cd_u128 a, uint32_t n)
        {
            if (n == 0) return a;
            if (n >= 64) return cd_u128_make(a.hi >> (n - 64), 0);
            return cd_u128_make((a.lo >> n) | (a.hi << (64 - n)), a.hi >> n);
        }

        static inline cd_u128 cd_u128_wide_mul(uint64_t a, uint64_t b)
        {
            uint64_t al = (uint32_t)a, ah = a >> 32, bl = (uint32_t)b, bh = b >> 32;
            uint64_t low = al * bl, first = ah * bl, second = al * bh;
            uint64_t middle = (low >> 32) + (uint32_t)first + (uint32_t)second;
            return cd_u128_make((middle << 32) | (uint32_t)low, ah * bh + (first >> 32) + (second >> 32) + (middle >> 32));
        }

        static inline cd_u128 cd_u128_mul(cd_u128 a, cd_u128 b)
        {
            cd_u128 r = cd_u128_wide_mul(a.lo, b.lo);
            r.hi += a.lo * b.hi + a.hi * b.lo;
            return r;
        }

        static inline cd_u128 cd_u128_divide(cd_u128 a, cd_u128 b, cd_u128* rest)
        {
            cd_u128 quotient = { 0, 0 };
            cd_u128 remainder = { 0, 0 };
            if (b.lo == 0 && b.hi == 0) __builtin_trap();
            for (int bit = 127; bit >= 0; bit--)
            {
                bool carried = (remainder.hi >> 63) != 0;
                remainder = cd_u128_shl(remainder, 1);
                remainder.lo |= cd_u128_shr(a, (uint32_t)bit).lo & 1;
                if (carried || cd_u128_cmp(remainder, b) >= 0)
                {
                    remainder = cd_u128_sub(remainder, b);
                    quotient = cd_u128_or(quotient, cd_u128_shl(cd_u128_from_u64(1), (uint32_t)bit));
                }
            }
            if (rest) *rest = remainder;
            return quotient;
        }

        static inline cd_u128 cd_u128_div(cd_u128 a, cd_u128 b) { return cd_u128_divide(a, b, 0); }
        static inline cd_u128 cd_u128_rem(cd_u128 a, cd_u128 b) { cd_u128 r; cd_u128_divide(a, b, &r); return r; }
        static inline bool cd_u128_add_overflow(cd_u128 a, cd_u128 b, cd_u128* r) { *r = cd_u128_add(a, b); return cd_u128_cmp(*r, a) < 0; }
        static inline bool cd_u128_sub_overflow(cd_u128 a, cd_u128 b, cd_u128* r) { *r = cd_u128_sub(a, b); return cd_u128_cmp(a, b) < 0; }

        static inline bool cd_u128_mul_overflow(cd_u128 a, cd_u128 b, cd_u128* r)
        {
            *r = cd_u128_mul(a, b);
            if (a.hi != 0 && b.hi != 0) return true;
            cd_u128 first = cd_u128_wide_mul(a.hi, b.lo), second = cd_u128_wide_mul(a.lo, b.hi), low = cd_u128_wide_mul(a.lo, b.lo);
            if (first.hi != 0 || second.hi != 0) return true;
            uint64_t high = low.hi + first.lo;
            if (high < low.hi) return true;
            return high + second.lo < high;
        }

        static inline cd_i128 cd_i128_of(cd_u128 v) { cd_i128 r = { v.lo, v.hi }; return r; }
        static inline cd_u128 cd_i128_bits(cd_i128 v) { return cd_u128_make(v.lo, v.hi); }
        static inline bool cd_i128_negative(cd_i128 v) { return (v.hi >> 63) != 0; }
        static inline cd_u128 cd_u128_negate(cd_u128 v) { return cd_u128_sub(cd_u128_from_u64(0), v); }
        static inline cd_u128 cd_i128_magnitude(cd_i128 v) { return cd_i128_negative(v) ? cd_u128_negate(cd_i128_bits(v)) : cd_i128_bits(v); }
        static inline cd_i128 cd_i128_from_u64(uint64_t v) { return cd_i128_of(cd_u128_from_u64(v)); }
        static inline cd_i128 cd_i128_from_i64(int64_t v) { return cd_i128_of(cd_u128_from_i64(v)); }
        static inline cd_i128 cd_i128_and(cd_i128 a, cd_i128 b) { return cd_i128_of(cd_u128_and(cd_i128_bits(a), cd_i128_bits(b))); }
        static inline cd_i128 cd_i128_or(cd_i128 a, cd_i128 b) { return cd_i128_of(cd_u128_or(cd_i128_bits(a), cd_i128_bits(b))); }
        static inline cd_i128 cd_i128_xor(cd_i128 a, cd_i128 b) { return cd_i128_of(cd_u128_xor(cd_i128_bits(a), cd_i128_bits(b))); }
        static inline cd_i128 cd_i128_not(cd_i128 a) { return cd_i128_of(cd_u128_not(cd_i128_bits(a))); }
        static inline cd_i128 cd_i128_add(cd_i128 a, cd_i128 b) { return cd_i128_of(cd_u128_add(cd_i128_bits(a), cd_i128_bits(b))); }
        static inline cd_i128 cd_i128_sub(cd_i128 a, cd_i128 b) { return cd_i128_of(cd_u128_sub(cd_i128_bits(a), cd_i128_bits(b))); }
        static inline cd_i128 cd_i128_mul(cd_i128 a, cd_i128 b) { return cd_i128_of(cd_u128_mul(cd_i128_bits(a), cd_i128_bits(b))); }
        static inline cd_i128 cd_i128_shl(cd_i128 a, uint32_t n) { return cd_i128_of(cd_u128_shl(cd_i128_bits(a), n)); }

        static inline cd_i128 cd_i128_shr(cd_i128 a, uint32_t n)
        {
            cd_u128 bits = cd_i128_bits(a);
            return cd_i128_of(cd_i128_negative(a) ? cd_u128_not(cd_u128_shr(cd_u128_not(bits), n)) : cd_u128_shr(bits, n));
        }

        static inline int cd_i128_cmp(cd_i128 a, cd_i128 b)
        {
            if (cd_i128_negative(a) != cd_i128_negative(b)) return cd_i128_negative(a) ? -1 : 1;
            return cd_u128_cmp(cd_i128_bits(a), cd_i128_bits(b));
        }

        static inline cd_i128 cd_i128_div(cd_i128 a, cd_i128 b)
        {
            cd_u128 q = cd_u128_div(cd_i128_magnitude(a), cd_i128_magnitude(b));
            return cd_i128_of(cd_i128_negative(a) != cd_i128_negative(b) ? cd_u128_negate(q) : q);
        }

        static inline cd_i128 cd_i128_rem(cd_i128 a, cd_i128 b)
        {
            cd_u128 r = cd_u128_rem(cd_i128_magnitude(a), cd_i128_magnitude(b));
            return cd_i128_of(cd_i128_negative(a) ? cd_u128_negate(r) : r);
        }

        static inline bool cd_i128_add_overflow(cd_i128 a, cd_i128 b, cd_i128* r)
        {
            *r = cd_i128_add(a, b);
            return cd_i128_negative(a) == cd_i128_negative(b) && cd_i128_negative(*r) != cd_i128_negative(a);
        }

        static inline bool cd_i128_sub_overflow(cd_i128 a, cd_i128 b, cd_i128* r)
        {
            *r = cd_i128_sub(a, b);
            return cd_i128_negative(a) != cd_i128_negative(b) && cd_i128_negative(*r) != cd_i128_negative(a);
        }

        static inline bool cd_i128_mul_overflow(cd_i128 a, cd_i128 b, cd_i128* r)
        {
            cd_u128 magnitude;
            bool wide = cd_u128_mul_overflow(cd_i128_magnitude(a), cd_i128_magnitude(b), &magnitude);
            bool negative = cd_i128_negative(a) != cd_i128_negative(b);
            cd_u128 limit = cd_u128_make(negative ? 0 : UINT64_MAX, negative ? (uint64_t)1 << 63 : (uint64_t)INT64_MAX);
            *r = cd_i128_mul(a, b);
            return wide || cd_u128_cmp(magnitude, limit) > 0;
        }

        static inline double cd_u128_to_double(cd_u128 v)
        {
            if (v.hi == 0) return (double)v.lo;
            uint32_t n = 64 - (uint32_t)__builtin_clzll(v.hi);
            uint64_t top = cd_u128_shr(v, n).lo | ((v.lo << (64 - n)) != 0);
            return (double)top * (n == 64 ? 18446744073709551616.0 : (double)((uint64_t)1 << n));
        }

        static inline float cd_u128_to_float(cd_u128 v)
        {
            if (v.hi == 0) return (float)v.lo;
            uint32_t n = 64 - (uint32_t)__builtin_clzll(v.hi);
            uint64_t top = cd_u128_shr(v, n).lo | ((v.lo << (64 - n)) != 0);
            return (float)top * (n == 64 ? 18446744073709551616.0f : (float)((uint64_t)1 << n));
        }

        static inline double cd_i128_to_double(cd_i128 v) { double r = cd_u128_to_double(cd_i128_magnitude(v)); return cd_i128_negative(v) ? -r : r; }
        static inline float cd_i128_to_float(cd_i128 v) { float r = cd_u128_to_float(cd_i128_magnitude(v)); return cd_i128_negative(v) ? -r : r; }

        static inline cd_u128 cd_u128_from_double(double v)
        {
            uint64_t hi = (uint64_t)(v / 18446744073709551616.0);
            return cd_u128_make((uint64_t)(v - (double)hi * 18446744073709551616.0), hi);
        }

        static inline cd_i128 cd_i128_from_double(double v)
        {
            return cd_i128_of(v < 0 ? cd_u128_negate(cd_u128_from_double(-v)) : cd_u128_from_double(v));
        }

        """;
}
