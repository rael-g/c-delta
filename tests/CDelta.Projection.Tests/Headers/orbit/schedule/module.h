#ifndef ORBIT_SCHEDULE_MODULE_H
#define ORBIT_SCHEDULE_MODULE_H

#include <stddef.h>
#include <stdint.h>

#include "orbit/journal/sink.h"
#include "orbit/result/status.h"
#include "orbit/tuning/options.h"

/** A named input of a module, satisfied by a provider of its protocol. */
typedef struct orbit_port {
    const char* name;
    const char* protocol;
    int32_t required;
} orbit_port;

/** Describes a kind of unit and how to run one. */
typedef struct orbit_module {
    const char* kind;
    const char* const* protocols;
    size_t protocol_count;
    const orbit_port* ports;
    size_t port_count;
    void* state;
    orbit_status (*boot)(void* state, const orbit_options* options);
    void (*halt)(void* state);
} orbit_module;

/** Telemetry source reached through the table its first field points to. */
typedef struct orbit_probe_table {
    int32_t (*sample)(void* probe);
    void (*calibrate)(void* probe, float offset);
} orbit_probe_table;

typedef struct orbit_probe {
    const orbit_probe_table* table;
} orbit_probe;

/**
 * Averages a few samples of a probe.
 * @ann rounds: default(value: 4)
 */
int32_t orbit_probe_average(orbit_probe* probe, int32_t rounds);

/**
 * Looks up a built-in module.
 * @param[out] out_module the description, owned by the library
 * @ann kind: text
 * @ann out_module: borrowed(scope: static)
 */
orbit_status orbit_module_builtin(const char* kind, const orbit_module** out_module);

#endif
