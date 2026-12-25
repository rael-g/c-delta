#ifdef _WIN32
#include <intrin.h>
#endif
#ifdef __aarch64__
#include <arm_neon.h>
#else
#include <immintrin.h>
#endif

int after_intrinsics(int value);
