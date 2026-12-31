#ifndef ORBIT_RESULT_STATUS_H
#define ORBIT_RESULT_STATUS_H

/** Outcome of an orbit call. Negative values are failures. */
typedef enum orbit_status {
    ORBIT_OK = 0,
    ORBIT_PENDING = 1,
    ORBIT_ERR_ARGUMENT = -1,
    ORBIT_ERR_MISSING = -2,
    ORBIT_ERR_DUPLICATE = -3,
    ORBIT_ERR_CYCLE = -4,
    ORBIT_ERR_EXHAUSTED = -5
} orbit_status;

/** The spelled name of a status, for reports. */
const char* orbit_status_name(orbit_status status);

#endif
