#ifndef ORBIT_JOURNAL_SINK_H
#define ORBIT_JOURNAL_SINK_H

#include "orbit/journal/severity.h"

/** Receives one journal line. The line is valid during the call. */
typedef void (*orbit_sink_fn)(void* ctx, orbit_severity severity, const char* line);

/** A journal the caller implements. */
typedef struct orbit_journal {
    void* ctx;
    void (*append)(void* ctx, orbit_severity severity, const char* line);
    int (*sync)(void* ctx);
} orbit_journal;

#endif
