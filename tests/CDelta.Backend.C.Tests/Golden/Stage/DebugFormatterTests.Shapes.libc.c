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

void cd_shapes_libc_write_stderr(const uint8_t* bytes, size_t length)
{
    fflush(NULL);
    fwrite(bytes, 1, length, stderr);
}

noreturn void cd_shapes_libc_abort(void)
{
    abort();
}

void cd_shapes_libc_ignore_broken_pipe(void)
{
#ifdef SIGPIPE
    signal(SIGPIPE, SIG_IGN);
#endif
}
