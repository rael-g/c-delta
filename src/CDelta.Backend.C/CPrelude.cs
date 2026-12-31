namespace CDelta.Backend.C;

internal static class CPrelude
{
    public const string Includes = """
        #include <stdint.h>
        #include <stddef.h>
        #include <stdbool.h>
        #include <stdalign.h>
        #include <stdnoreturn.h>

        """;

    public const string DeclaredBuiltins = """
        #if defined(__GNUC__) && !defined(__clang__)
        #pragma GCC diagnostic ignored "-Wbuiltin-declaration-mismatch"
        #endif

        """;

    public const string NativeInt128 = """
        #ifndef CD_INT128_TYPES
        #define CD_INT128_TYPES
        __extension__ typedef __int128 cd_i128;
        __extension__ typedef unsigned __int128 cd_u128;
        #endif

        """;

    public const string EmulatedInt128 = """
        #ifndef CD_INT128_TYPES
        #define CD_INT128_TYPES
        typedef struct { uint64_t lo; uint64_t hi; } cd_i128;
        typedef struct { uint64_t lo; uint64_t hi; } cd_u128;
        #endif

        """;

    public const string NativeF16 = """
        #ifndef CD_F16_TYPES
        #define CD_F16_TYPES
        #if defined(__FLT16_MANT_DIG__)
        #define CD_F16_SCALAR
        __extension__ typedef _Float16 cd_f16;
        #else
        typedef struct { uint16_t bits; } cd_f16;
        #endif
        #endif

        """;

    public const string EmulatedF16 = """
        #ifndef CD_F16_TYPES
        #define CD_F16_TYPES
        typedef struct { uint16_t bits; } cd_f16;
        #endif

        """;

    public const string F16Helpers = """
        static inline uint16_t cd_f16_bits(cd_f16 v)
        {
            uint16_t bits;
            __builtin_memcpy(&bits, &v, sizeof(bits));
            return bits;
        }

        static inline cd_f16 cd_f16_from_bits(uint16_t bits)
        {
            cd_f16 v;
            __builtin_memcpy(&v, &bits, sizeof(v));
            return v;
        }

        static inline cd_f16 cd_f16_neg(cd_f16 v)
        {
            return cd_f16_from_bits((uint16_t)(cd_f16_bits(v) ^ 0x8000u));
        }

        static inline float cd_f16_rem(float a, float b)
        {
            if (a - a != 0.0f || b != b || b == 0.0f)
            {
                return 0.0f / 0.0f;
            }

            if (b - b != 0.0f)
            {
                return a;
            }

            int64_t units = (int64_t)(a * 16777216.0f) % (int64_t)(b * 16777216.0f);
            return units == 0 ? a * 0.0f : (float)units / 16777216.0f;
        }

        #if defined(CD_F16_SCALAR)
        #define CD_F16(value, bits) ((cd_f16)(value))
        #define CD_F16_INIT(value, bits) ((cd_f16)(value))
        #else
        #define CD_F16(value, bits) ((cd_f16){ bits })
        #define CD_F16_INIT(value, bits) { bits }
        #endif

        #if defined(CD_F16_SCALAR) && !(defined(__clang__) && defined(__MINGW32__))
        static inline float cd_f16_to_f32(cd_f16 v)
        {
            return (float)v;
        }

        static inline cd_f16 cd_f16_from_f64(double v)
        {
            return (cd_f16)v;
        }
        #else
        static inline float cd_f16_to_f32(cd_f16 v)
        {
            uint16_t stored = cd_f16_bits(v);
            uint32_t sign = (uint32_t)(stored & 0x8000u) << 16;
            uint32_t exponent = (uint32_t)(stored >> 10) & 0x1Fu;
            uint32_t mantissa = stored & 0x3FFu;
            uint32_t bits = sign;
            float result;
            if (exponent == 0x1Fu)
            {
                bits |= 0x7F800000u | (mantissa << 13);
            }
            else if (exponent != 0u)
            {
                bits |= ((exponent + 112u) << 23) | (mantissa << 13);
            }
            else if (mantissa != 0u)
            {
                exponent = 113u;
                while ((mantissa & 0x400u) == 0u)
                {
                    mantissa <<= 1;
                    exponent--;
                }

                bits |= (exponent << 23) | ((mantissa & 0x3FFu) << 13);
            }

            __builtin_memcpy(&result, &bits, sizeof(result));
            return result;
        }

        static inline cd_f16 cd_f16_from_f64(double v)
        {
            uint64_t bits;
            __builtin_memcpy(&bits, &v, sizeof(bits));
            uint16_t sign = (uint16_t)((bits >> 48) & 0x8000u);
            int32_t exponent = (int32_t)((bits >> 52) & 0x7FFu) - 1023;
            uint64_t mantissa = bits & 0xFFFFFFFFFFFFFULL;
            if (exponent == 1024 && mantissa != 0u)
            {
                return cd_f16_from_bits((uint16_t)(sign | 0x7E00u | (uint16_t)(mantissa >> 42)));
            }

            if (exponent > 15)
            {
                return cd_f16_from_bits((uint16_t)(sign | 0x7C00u));
            }

            if (exponent < -25)
            {
                return cd_f16_from_bits(sign);
            }

            mantissa |= 1ULL << 52;
            int32_t shift = 42 + (exponent < -14 ? -14 - exponent : 0);
            uint32_t magnitude = (uint32_t)(mantissa >> shift);
            uint64_t rest = mantissa & ((1ULL << shift) - 1u);
            uint64_t half = 1ULL << (shift - 1);
            if (rest > half || (rest == half && (magnitude & 1u) != 0u))
            {
                magnitude++;
            }

            uint32_t biased = exponent < -14 ? 0u : (uint32_t)(exponent + 14);
            return cd_f16_from_bits((uint16_t)(sign | ((biased << 10) + magnitude)));
        }
        #endif

        """;

    public const string UnusedMarker = """
        #if defined(__GNUC__) || defined(__clang__)
        #define CD_UNUSED __attribute__((unused))
        #else
        #define CD_UNUSED
        #endif

        """;

    public const string ExportMarker = """
        #if defined(_WIN32)
        #define CD_EXPORT __declspec(dllexport)
        #else
        #define CD_EXPORT __attribute__((visibility("default")))
        #endif

        """;

    public const string LinkageMarkers = """
        #if defined(_MSC_VER)
        #define CD_WEAK
        #define CD_WEAK_NAME(n) n##_default
        #define CD_WEAK_ALIAS(n) __pragma(comment(linker, "/alternatename:" #n "=" #n "_default"))
        #define CD_SECTION_FN(s) __declspec(code_seg(s))
        #define CD_SECTION_DATA(s) __pragma(section(s, read, write)) __declspec(allocate(s))
        #define CD_SECTION_RODATA(s) __pragma(section(s, read)) __declspec(allocate(s))
        #else
        #define CD_WEAK __attribute__((weak))
        #define CD_WEAK_NAME(n) n
        #define CD_WEAK_ALIAS(n)
        #define CD_SECTION_FN(s) __attribute__((section(s), used))
        #define CD_SECTION_DATA(s) __attribute__((section(s), used))
        #define CD_SECTION_RODATA(s) __attribute__((section(s), used))
        #endif

        """;

    public const string FnType = "typedef void (*cd_fn)(void);\ntypedef union { cd_fn fn; const void* up; } cd_slot;\n";

    public const string DynType = "typedef struct { void* self; const cd_slot* table; } cd_dyn;\n";

    public const string ClosureType = "typedef struct { cd_fn fn; void* ctx; uint64_t word; } cd_closure;\n";

    public const string TextEql = """
        static inline bool cd_text_eql(cd_T_slice_const_uint8_t a, cd_T_slice_const_uint8_t b)
        {
            return a.len == b.len && (a.len == 0 || __builtin_memcmp(a.ptr, b.ptr, (size_t)a.len) == 0);
        }

        """;

    public const string Atomics = """
        #if defined(__TINYC__)
        #include <stdatomic.h>
        #endif
        #if defined(_MSC_VER) && !defined(__clang__)
        #include <intrin.h>
        static __forceinline unsigned __int64 cd_atomic_cas_bits(volatile void* target, unsigned __int64 value, unsigned __int64 comparand, size_t size)
        {
            switch (size)
            {
                case 1: return (unsigned char)_InterlockedCompareExchange8((volatile char*)target, (char)value, (char)comparand);
                case 2: return (unsigned short)_InterlockedCompareExchange16((volatile short*)target, (short)value, (short)comparand);
                case 4: return (unsigned long)_InterlockedCompareExchange((volatile long*)target, (long)value, (long)comparand);
                default: return (unsigned __int64)_InterlockedCompareExchange64((volatile __int64*)target, (__int64)value, (__int64)comparand);
            }
        }
        #define CD_ATOMIC_UPDATE(T, p, v, next, r, result) \
            do { union { T value; unsigned __int64 bits; } cd_old, cd_new; T cd_operand = (v); cd_old.bits = 0; cd_new.bits = 0; \
            do { cd_old.bits = cd_atomic_cas_bits((p), 0, 0, sizeof(T)); cd_new.value = (next); } \
            while (cd_atomic_cas_bits((p), cd_new.bits, cd_old.bits, sizeof(T)) != cd_old.bits); \
            *(r) = (result).value; } while (0)
        #define CD_ATOMIC_LOAD(T, p, r) \
            do { union { T value; unsigned __int64 bits; } cd_old; cd_old.bits = cd_atomic_cas_bits((volatile void*)(p), 0, 0, sizeof(T)); *(r) = cd_old.value; } while (0)
        #define CD_ATOMIC_EXCHANGE(T, p, v, r) CD_ATOMIC_UPDATE(T, p, v, cd_operand, r, cd_old)
        #define CD_ATOMIC_STORE(T, p, v) do { T cd_ignored; CD_ATOMIC_EXCHANGE(T, p, v, &cd_ignored); (void)cd_ignored; } while (0)
        #define CD_ATOMIC_ADD(T, p, v, r) CD_ATOMIC_UPDATE(T, p, v, (T)((unsigned __int64)cd_old.value + (unsigned __int64)cd_operand), r, cd_new)
        #define CD_ATOMIC_SUB(T, p, v, r) CD_ATOMIC_UPDATE(T, p, v, (T)((unsigned __int64)cd_old.value - (unsigned __int64)cd_operand), r, cd_new)
        #define CD_ATOMIC_AND(T, p, v, r) CD_ATOMIC_UPDATE(T, p, v, (T)(cd_old.value & cd_operand), r, cd_old)
        #define CD_ATOMIC_OR(T, p, v, r) CD_ATOMIC_UPDATE(T, p, v, (T)(cd_old.value | cd_operand), r, cd_old)
        #define CD_ATOMIC_CAS(T, p, v, c, r) \
            do { union { T value; unsigned __int64 bits; } cd_new, cd_old; cd_new.bits = 0; cd_old.bits = 0; cd_new.value = (v); cd_old.value = (c); \
            cd_old.bits = cd_atomic_cas_bits((p), cd_new.bits, cd_old.bits, sizeof(T)); *(r) = cd_old.value; } while (0)
        #define CD_ATOMIC_FENCE() do { volatile long cd_barrier = 0; (void)_InterlockedExchange(&cd_barrier, 1); } while (0)
        #else
        #define CD_ATOMIC_LOAD(T, p, r) __atomic_load((p), (r), __ATOMIC_SEQ_CST)
        #define CD_ATOMIC_STORE(T, p, v) do { T cd_value = (v); __atomic_store((p), &cd_value, __ATOMIC_SEQ_CST); } while (0)
        #define CD_ATOMIC_EXCHANGE(T, p, v, r) do { T cd_value = (v); __atomic_exchange((p), &cd_value, (r), __ATOMIC_SEQ_CST); } while (0)
        #define CD_ATOMIC_CAS(T, p, v, c, r) \
            do { T cd_value = (v); *(r) = (c); (void)__atomic_compare_exchange((p), (r), &cd_value, 0, __ATOMIC_SEQ_CST, __ATOMIC_SEQ_CST); } while (0)
        #define CD_ATOMIC_ADD(T, p, v, r) (*(r) = __atomic_add_fetch((p), (v), __ATOMIC_SEQ_CST))
        #define CD_ATOMIC_SUB(T, p, v, r) (*(r) = __atomic_sub_fetch((p), (v), __ATOMIC_SEQ_CST))
        #define CD_ATOMIC_AND(T, p, v, r) (*(r) = __atomic_fetch_and((p), (v), __ATOMIC_SEQ_CST))
        #define CD_ATOMIC_OR(T, p, v, r) (*(r) = __atomic_fetch_or((p), (v), __ATOMIC_SEQ_CST))
        #define CD_ATOMIC_FENCE() __atomic_thread_fence(__ATOMIC_SEQ_CST)
        #endif

        """;

    public const string Utf8Next = """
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

        """;

    public const string Alloca = """
        #if defined(_MSC_VER)
        #include <malloc.h>
        #define CD_ALLOCA_RAW(n) _alloca(n)
        #else
        #define CD_ALLOCA_RAW(n) __builtin_alloca(n)
        #endif
        #define cd_alloca(n, a) ((void*)(((uintptr_t)CD_ALLOCA_RAW((n) + (a) - 1) + (a) - 1) & ~(uintptr_t)((a) - 1)))

        """;

    public const string PackageMarker = "@@PACKAGE@@";

    public const string LibcProtocol = """
        void cd_@@PACKAGE@@_libc_write_stderr(const uint8_t* bytes, size_t length);
        noreturn void cd_@@PACKAGE@@_libc_abort(void);

        """;

    public const string LibcWriteStdout = "cd_@@PACKAGE@@_libc_write_stdout";

    public const string StdoutProtocol = """
        void cd_@@PACKAGE@@_libc_write_stdout(const uint8_t* bytes, size_t length);

        """;

    public const string StdoutUnit = """

        void cd_@@PACKAGE@@_libc_write_stdout(const uint8_t* bytes, size_t length)
        {
            fwrite(bytes, 1, length, stdout);
            fflush(stdout);
        }

        """;

    public const string EntryProtocol = """
        void cd_@@PACKAGE@@_libc_ignore_broken_pipe(void);

        """;

    public const string EntryUnit = """

        void cd_@@PACKAGE@@_libc_ignore_broken_pipe(void)
        {
        #ifdef SIGPIPE
            signal(SIGPIPE, SIG_IGN);
        #endif
        }

        """;

    public const string EntryCall = "cd_@@PACKAGE@@_libc_ignore_broken_pipe();";

    public const string LibcUnit = """
        #if defined(__linux__)
        #define _GNU_SOURCE
        #endif
        #if defined(__APPLE__)
        #define _DARWIN_C_SOURCE
        #endif
        #define _POSIX_C_SOURCE 200809L
        #if !defined(__wasi__)
        #include <signal.h>
        #endif
        #include <stdint.h>
        #include <stddef.h>
        #include <stdnoreturn.h>
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>

        void cd_@@PACKAGE@@_libc_write_stderr(const uint8_t* bytes, size_t length)
        {
            fflush(NULL);
            fwrite(bytes, 1, length, stderr);
        }

        noreturn void cd_@@PACKAGE@@_libc_abort(void)
        {
            abort();
        }

        """;

    public const string TraceCounter = """
        static _Thread_local uint32_t cd_trace_len;

        """;

    public const string TraceRing = """
        #define CD_TRACE_CAPACITY 32u

        typedef struct { const char* file; int32_t line; } cd_trace_entry;

        static _Thread_local cd_trace_entry cd_trace[CD_TRACE_CAPACITY];

        """;

    public const string TracePush = """
        static void cd_trace_push(const char* file, int32_t line)
        {
            cd_trace[cd_trace_len % CD_TRACE_CAPACITY].file = file;
            cd_trace[cd_trace_len % CD_TRACE_CAPACITY].line = line;
            cd_trace_len++;
        }

        """;

    public const string TracePrint = """
        static void cd_trace_print(void)
        {
            if (cd_trace_len == 0)
            {
                return;
            }

            uint32_t first = cd_trace_len > CD_TRACE_CAPACITY ? cd_trace_len - CD_TRACE_CAPACITY : 0;
            cd_write_text("error return trace:\n");
            for (uint32_t i = first; i < cd_trace_len; i++)
            {
                cd_write_text("  ");
                cd_write_text(cd_trace[i % CD_TRACE_CAPACITY].file);
                cd_write_text(":");
                cd_write_int(cd_trace[i % CD_TRACE_CAPACITY].line);
                cd_write_text("\n");
            }
        }

        """;

    public const string LibcWriters = """
        static void cd_write_text(const char* text)
        {
            size_t length = 0;
            while (text[length] != 0)
            {
                length++;
            }

            cd_@@PACKAGE@@_libc_write_stderr((const uint8_t*)text, length);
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

            cd_@@PACKAGE@@_libc_write_stderr((const uint8_t*)(digits + position), (size_t)(16 - position));
        }

        """;

    public const string StackTraces = """
        #define CD_STACK_CAPACITY 32
        #if defined(__GNUC__) || defined(__clang__)
        #define CD_NOINLINE __attribute__((noinline))
        #else
        #define CD_NOINLINE __declspec(noinline)
        #endif

        #if defined(CD_ABSOLUTE_FRAMES)
        #define CD_IMAGE_BASE ((uintptr_t)0)
        #elif defined(_WIN32)
        __declspec(dllimport) unsigned short __stdcall RtlCaptureStackBackTrace(unsigned long skip, unsigned long count, void** frames, unsigned long* hash);
        extern const char __ImageBase;
        #define CD_IMAGE_BASE ((uintptr_t)&__ImageBase)
        #elif defined(__APPLE__)
        extern const char __dso_handle;
        #define CD_IMAGE_BASE ((uintptr_t)&__dso_handle)
        #elif !defined(__wasm__)
        extern const char __ehdr_start[] __attribute__((visibility("hidden")));
        #define CD_IMAGE_BASE ((uintptr_t)__ehdr_start)
        #else
        #define CD_IMAGE_BASE ((uintptr_t)0)
        #endif

        #if defined(__x86_64__) || defined(__i386__) || defined(__aarch64__)
        #define CD_FRAME_NEXT 0
        #define CD_FRAME_RETURN 1
        #elif defined(__riscv)
        #define CD_FRAME_NEXT (-2)
        #define CD_FRAME_RETURN (-1)
        #endif

        #if defined(_WIN32) && defined(__x86_64__) && !defined(CD_ABSOLUTE_FRAMES)
        #define CD_TEB_STACK_BASE_OFFSET 8
        #define CD_TEB_STACK_LIMIT_OFFSET 16
        #if defined(_MSC_VER) && !defined(__clang__)
        unsigned __int64 __readgsqword(unsigned long offset);
        #define CD_STACK_END() ((uintptr_t)__readgsqword(CD_TEB_STACK_BASE_OFFSET))
        #define CD_STACK_START() ((uintptr_t)__readgsqword(CD_TEB_STACK_LIMIT_OFFSET))
        #else
        static uintptr_t cd_stack_end(void)
        {
            uintptr_t end;
            __asm__("movq %%gs:%c1, %0" : "=r"(end) : "i"(CD_TEB_STACK_BASE_OFFSET));
            return end;
        }

        static uintptr_t cd_stack_start(void)
        {
            uintptr_t start;
            __asm__("movq %%gs:%c1, %0" : "=r"(start) : "i"(CD_TEB_STACK_LIMIT_OFFSET));
            return start;
        }
        #define CD_STACK_END() cd_stack_end()
        #define CD_STACK_START() cd_stack_start()
        #endif
        #else
        #define CD_STACK_END() UINTPTR_MAX
        #define CD_STACK_START() ((uintptr_t)0)
        #endif

        static uintptr_t cd_panic_site;
        static uintptr_t cd_fault_pc;
        static uintptr_t cd_fault_fp;

        #if defined(CD_FRAME_NEXT)
        static int32_t cd_stack_walk(uintptr_t* frame, uintptr_t* frames, int32_t count)
        {
            uintptr_t start = CD_STACK_START();
            uintptr_t end = CD_STACK_END();
            while (count < CD_STACK_CAPACITY && frame != 0 && (uintptr_t)frame % sizeof(uintptr_t) == 0 && (uintptr_t)frame >= start && (uintptr_t)frame < end - 2 * sizeof(uintptr_t))
            {
                uintptr_t address = frame[CD_FRAME_RETURN];
                uintptr_t* next = (uintptr_t*)frame[CD_FRAME_NEXT];
                if (address == 0)
                {
                    break;
                }

                frames[count++] = address;
                if ((uintptr_t)next <= (uintptr_t)frame)
                {
                    break;
                }

                frame = next;
            }

            return count;
        }
        #endif

        static CD_NOINLINE int32_t cd_stack_capture(uintptr_t* frames)
        {
            int32_t count = 0;
        #if defined(CD_FRAME_NEXT)
            if (cd_fault_pc != 0)
            {
                frames[count++] = cd_fault_pc + 1;
                return cd_stack_walk((uintptr_t*)cd_fault_fp, frames, count);
            }
        #endif
        #if defined(_WIN32) && !defined(CD_ABSOLUTE_FRAMES)
            void* captured[CD_STACK_CAPACITY];
            unsigned short found = RtlCaptureStackBackTrace(0, CD_STACK_CAPACITY, captured, 0);
            for (unsigned short i = 0; i < found && captured[i] != 0; i++)
            {
                frames[count++] = (uintptr_t)captured[i];
            }
        #elif defined(CD_FRAME_NEXT)
            count = cd_stack_walk((uintptr_t*)__builtin_frame_address(0), frames, count);
        #else
            (void)frames;
        #endif
            return count;
        }

        static int32_t cd_stack_offsets(uintptr_t* frames)
        {
            int32_t count = cd_stack_capture(frames);
            int32_t first = 0;
            for (int32_t i = 0; i < count; i++)
            {
                if (frames[i] == cd_panic_site)
                {
                    first = i;
                    break;
                }
            }

            for (int32_t i = first; i < count; i++)
            {
                frames[i - first] = frames[i] - CD_IMAGE_BASE;
            }

            return count - first;
        }

        """;
    public const string StackHere = """
        static CD_NOINLINE int32_t cd_stack_here(uintptr_t* out, int32_t capacity)
        {
            cd_panic_site = (uintptr_t)__builtin_return_address(0);
            uintptr_t captured[CD_STACK_CAPACITY];
            int32_t count = cd_stack_offsets(captured);
            if (count > capacity)
            {
                count = capacity;
            }

            for (int32_t i = 0; i < count; i++)
            {
                out[i] = captured[i];
            }

            return count;
        }

        """;

    public const string AbsoluteFrames = """
        #define CD_ABSOLUTE_FRAMES 1

        """;

    public const string StackPrint = """
        static void cd_write_hex(uintptr_t value)
        {
            char digits[2 * sizeof(uintptr_t)];
            size_t position = sizeof(digits);
            do
            {
                digits[--position] = "0123456789abcdef"[value % 16];
                value /= 16;
            }
            while (value != 0);

            cd_@@PACKAGE@@_libc_write_stderr((const uint8_t*)(digits + position), sizeof(digits) - position);
        }

        static const char cd_build_text[] = "@@CD_BUILD_ID@@";

        static void cd_stack_print(void)
        {
            uintptr_t frames[CD_STACK_CAPACITY];
            int32_t count = cd_stack_offsets(frames);
            if (count == 0)
            {
                return;
            }

            cd_write_text("stack ");
            cd_write_text(cd_build_text);
            cd_write_text(":\n");
            for (int32_t i = 0; i < count; i++)
            {
                cd_write_text("  #");
                cd_write_int(i);
                cd_write_text(" +0x");
                cd_write_hex(frames[i]);
                cd_write_text("\n");
            }
        }

        """;

    public const string ReportError = """
        static void cd_report_error(const uint8_t* name, int32_t len)
        {
            cd_write_text("error: ");
            cd_@@PACKAGE@@_libc_write_stderr(name, (size_t)len);
            cd_write_text("\n");
            cd_trace_print();
        }

        """;

    public const string PanicWithLibc = """
        static noreturn void cd_default_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
        {
            cd_write_text("panic: ");
            cd_@@PACKAGE@@_libc_write_stderr(msg, (size_t)msg_len);
            cd_write_text("\n");
            if (line != 0)
            {
                cd_write_text("  at ");
                cd_write_text(file);
                cd_write_text(":");
                cd_write_int(line);
                cd_write_text("\n");
            }

            @@TRACE_CALL@@
            cd_@@PACKAGE@@_libc_abort();
        }

        """;

    public const string PanicWithoutLibc = """
        static noreturn void cd_default_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
        {
            (void)msg;
            (void)msg_len;
            (void)file;
            (void)line;
            __builtin_trap();
        }

        """;

    public const string PanicDirect = """
        static noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
        {
            cd_default_panic(msg, msg_len, file, line);
        }

        """;

    public const string PanicRecordingSite = """
        static CD_NOINLINE noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)
        {
            cd_panic_site = (uintptr_t)__builtin_return_address(0);
            cd_default_panic(msg, msg_len, file, line);
        }

        """;

    public const string FaultProtocol = """
        void cd_@@PACKAGE@@_libc_install_fault_handler(void (*target)(uintptr_t address, uintptr_t pc, uintptr_t fp));

        """;

    public const string FaultFramesMarker = "@@FRAMES@@";

    public const string FaultFramesSet = """
            cd_fault_pc = pc;
            cd_fault_fp = fp;
        """;

    public const string FaultPanic = """
        static noreturn void cd_fault(uintptr_t address, uintptr_t pc, uintptr_t fp)
        {
            static const char prefix[] = "access fault at 0x";
            static char message[sizeof(prefix) + 2 * sizeof(uintptr_t)];
            int32_t length = 0;
            for (; length < (int32_t)sizeof(prefix) - 1; length++)
            {
                message[length] = prefix[length];
            }

            int32_t digits = 1;
            for (uintptr_t rest = address >> 4; rest != 0; rest >>= 4)
            {
                digits++;
            }

            uintptr_t remaining = address;
            for (int32_t i = digits - 1; i >= 0; i--)
            {
                message[length + i] = "0123456789abcdef"[remaining & 15];
                remaining >>= 4;
            }

            length += digits;
            (void)pc;
            (void)fp;
            @@FRAMES@@
            @@PROBE@@
            cd_panic((const uint8_t*)message, length, "", 0);
        }

        """;

    public const string FaultProbeCallMarker = "@@PROBE@@";

    public const string FaultProbeMarker = "@@FUNCTION@@";

    public const string FaultProbe = """
            if (@@FUNCTION@@ != 0)
            {
                uint8_t* described = 0;
                int32_t described_length = @@FUNCTION@@(address, &described);
                if (described_length > 0)
                {
                    cd_panic(described, described_length, "", 0);
                }
            }

        """;

    public const string FaultCall = "cd_@@PACKAGE@@_libc_install_fault_handler(cd_fault);";

    public const string FaultUnit = """

        #if ((defined(__linux__) || defined(__APPLE__)) && (defined(__x86_64__) || defined(__aarch64__))) || (defined(_WIN32) && defined(__x86_64__))
        #define CD_FAULTS 1
        #endif

        #if defined(CD_FAULTS) && defined(_WIN32)
        #include <windows.h>
        #endif

        #if defined(CD_FAULTS)
        static void (*cd_@@PACKAGE@@_fault_target)(uintptr_t address, uintptr_t pc, uintptr_t fp);
        #endif

        #if defined(CD_FAULTS) && defined(_WIN32)
        static LONG WINAPI cd_@@PACKAGE@@_on_fault(EXCEPTION_POINTERS* info)
        {
            if (info->ExceptionRecord->ExceptionCode == EXCEPTION_ACCESS_VIOLATION)
            {
                uintptr_t address = info->ExceptionRecord->NumberParameters > 1 ? (uintptr_t)info->ExceptionRecord->ExceptionInformation[1] : 0;
                cd_@@PACKAGE@@_fault_target(address, (uintptr_t)info->ContextRecord->Rip, (uintptr_t)info->ContextRecord->Rbp);
            }

            return EXCEPTION_CONTINUE_SEARCH;
        }

        void cd_@@PACKAGE@@_libc_install_fault_handler(void (*target)(uintptr_t address, uintptr_t pc, uintptr_t fp))
        {
            cd_@@PACKAGE@@_fault_target = target;
            AddVectoredExceptionHandler(1, cd_@@PACKAGE@@_on_fault);
        }
        #elif defined(CD_FAULTS)
        enum { cd_@@PACKAGE@@_fault_stack_size = 1 << 18 };
        static _Alignas(16) char cd_@@PACKAGE@@_fault_stack[cd_@@PACKAGE@@_fault_stack_size];

        static void cd_@@PACKAGE@@_on_fault(int signal_number, siginfo_t* info, void* context)
        {
            ucontext_t* machine = (ucontext_t*)context;
        #if defined(__APPLE__) && defined(__x86_64__)
            uintptr_t pc = (uintptr_t)machine->uc_mcontext->__ss.__rip;
            uintptr_t fp = (uintptr_t)machine->uc_mcontext->__ss.__rbp;
        #elif defined(__APPLE__)
            uintptr_t pc = (uintptr_t)__darwin_arm_thread_state64_get_pc(machine->uc_mcontext->__ss);
            uintptr_t fp = (uintptr_t)__darwin_arm_thread_state64_get_fp(machine->uc_mcontext->__ss);
        #elif defined(__x86_64__)
            uintptr_t pc = (uintptr_t)machine->uc_mcontext.gregs[REG_RIP];
            uintptr_t fp = (uintptr_t)machine->uc_mcontext.gregs[REG_RBP];
        #else
            uintptr_t pc = (uintptr_t)machine->uc_mcontext.pc;
            uintptr_t fp = (uintptr_t)machine->uc_mcontext.regs[29];
        #endif
            (void)signal_number;
            cd_@@PACKAGE@@_fault_target((uintptr_t)info->si_addr, pc, fp);
        }

        void cd_@@PACKAGE@@_libc_install_fault_handler(void (*target)(uintptr_t address, uintptr_t pc, uintptr_t fp))
        {
            stack_t alternate;
            struct sigaction action;
            cd_@@PACKAGE@@_fault_target = target;
            memset(&alternate, 0, sizeof(alternate));
            alternate.ss_sp = cd_@@PACKAGE@@_fault_stack;
            alternate.ss_size = sizeof(cd_@@PACKAGE@@_fault_stack);
            sigaltstack(&alternate, NULL);
            memset(&action, 0, sizeof(action));
            action.sa_sigaction = cd_@@PACKAGE@@_on_fault;
            action.sa_flags = SA_SIGINFO | SA_ONSTACK;
            sigemptyset(&action.sa_mask);
            sigaction(SIGSEGV, &action, NULL);
            sigaction(SIGBUS, &action, NULL);
        }
        #else
        void cd_@@PACKAGE@@_libc_install_fault_handler(void (*target)(uintptr_t address, uintptr_t pc, uintptr_t fp))
        {
            (void)target;
        }
        #endif

        """;

    public const string PanicPrototype = """
        static noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line);

        """;
}
