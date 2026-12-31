#ifndef ORBIT_JOBS_TICKET_H
#define ORBIT_JOBS_TICKET_H

#include <stdint.h>

#include "orbit/result/status.h"

typedef void (*orbit_done_fn)(void* ctx, orbit_status outcome);

/** Work that finishes later. */
typedef struct orbit_ticket {
    orbit_status (*poll)(struct orbit_ticket* self, orbit_status* out_outcome);
    orbit_status (*await)(struct orbit_ticket* self, uint32_t timeout_ms);
    void (*on_done)(struct orbit_ticket* self, orbit_done_fn done, void* ctx);
    int (*cancel)(struct orbit_ticket* self);
} orbit_ticket;

/** Ends a ticket, finished or not. */
void orbit_ticket_close(orbit_ticket* ticket);

#endif
