#include <stdint.h>
#include "stray.h"

#define STRAY_SAVED_FRAME_POINTER 0x7ffffffff000ull

void stray_frame_fault(volatile int* target)
{
    uintptr_t frame[2];
    frame[0] = (uintptr_t)STRAY_SAVED_FRAME_POINTER;
    frame[1] = 1;
    __asm__ volatile("movq %0, %%rbp\n\tmovl $0, (%1)" : : "r"(frame), "r"(target) : "memory");
}
