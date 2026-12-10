#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include "stray.h"

#define STRAY_SAVED_FRAME_POINTER 0x7ffffffff000ull
#define STRAY_BELOW_STACK_FRAME_POINTER 0x10000ull
#define STRAY_BACKWARD_DISTANCE (4 * sizeof(uintptr_t))
#define STRAY_FAKE_RETURN_ADDRESS 1

void stray_frame_fault(volatile int* target)
{
    const char* mode = getenv("STRAY_MODE");
    uintptr_t frame[2];
    uintptr_t base = (uintptr_t)frame;
    frame[0] = (uintptr_t)STRAY_SAVED_FRAME_POINTER;
    frame[1] = STRAY_FAKE_RETURN_ADDRESS;
    if (mode != 0 && strcmp(mode, "below") == 0)
    {
        base = (uintptr_t)STRAY_BELOW_STACK_FRAME_POINTER;
    }
    else if (mode != 0 && strcmp(mode, "backward") == 0)
    {
        frame[0] = base - STRAY_BACKWARD_DISTANCE;
    }

    __asm__ volatile("movq %0, %%rbp\n\tmovl $0, (%1)" : : "r"(base), "r"(target) : "memory");
}
