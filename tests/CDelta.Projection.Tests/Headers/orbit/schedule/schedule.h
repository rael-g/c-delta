#ifndef ORBIT_SCHEDULE_SCHEDULE_H
#define ORBIT_SCHEDULE_SCHEDULE_H

#include <stddef.h>
#include <stdint.h>

#include "orbit/jobs/ticket.h"
#include "orbit/journal/sink.h"
#include "orbit/result/status.h"
#include "orbit/schedule/module.h"
#include "orbit/tuning/options.h"

/** A frozen copy of a plan. */
typedef struct orbit_snapshot orbit_snapshot;

/** The time source of a schedule. */
typedef struct orbit_clock orbit_clock;

typedef void (*orbit_finding_fn)(void* ctx, orbit_severity severity, const char* subject, const char* detail);

typedef int (*orbit_unit_fn)(void* ctx, const char* name);

/** Plans which units run and in what order. */
typedef struct orbit_schedule {
    orbit_status (*add_unit)(struct orbit_schedule* self, const char* name, const char* kind, const char* group, const orbit_options* options);
    orbit_status (*add_remote)(struct orbit_schedule* self, const char* name, const char* protocol);
    orbit_status (*connect)(struct orbit_schedule* self, const char* unit, const char* port, const char* provider);
    orbit_status (*precede)(struct orbit_schedule* self, const char* unit, const char* port, const char* earlier, const char* later);
    orbit_status (*prefer)(struct orbit_schedule* self, const char* protocol, const char* unit);
    orbit_status (*find)(struct orbit_schedule* self, const char* name, const char* protocol, void** out_unit);
    void (*watch)(struct orbit_schedule* self, orbit_sink_fn sink, void* sink_ctx);
    orbit_status (*audit)(struct orbit_schedule* self, orbit_finding_fn report, void* ctx);
    void (*each_unit)(struct orbit_schedule* self, orbit_unit_fn visit, void* ctx);
    orbit_status (*capture)(struct orbit_schedule* self, orbit_snapshot** out_snapshot);
    void (*discard)(struct orbit_schedule* self, orbit_snapshot* snapshot);
    orbit_status (*launch)(struct orbit_schedule* self, orbit_ticket** out_ticket);
    const orbit_clock* (*clock)(struct orbit_schedule* self);
    size_t struct_size;
} orbit_schedule;

/** A schedule together with the function that ends it. */
typedef struct orbit_schedule_owner {
    orbit_schedule* ref;
    void (*destroy)(orbit_schedule* self);
} orbit_schedule_owner;

orbit_status orbit_schedule_create(const orbit_limits* limits, const orbit_journal* journal, orbit_schedule_owner* out_owner);

/** Registers the modules a schedule may instantiate. */
orbit_status orbit_schedule_register(orbit_schedule* schedule, const orbit_module* modules, size_t count);

/** Ticks elapsed since the clock started. */
uint64_t orbit_clock_ticks(const orbit_clock* clock);

#endif
