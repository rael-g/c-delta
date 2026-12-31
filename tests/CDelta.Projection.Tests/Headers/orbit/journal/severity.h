#ifndef ORBIT_JOURNAL_SEVERITY_H
#define ORBIT_JOURNAL_SEVERITY_H

typedef enum orbit_severity {
    ORBIT_SEVERITY_TRACE = 0,
    ORBIT_SEVERITY_NOTICE = 1,
    ORBIT_SEVERITY_ALERT = 2
} orbit_severity;

/** Destinations a journal line may be copied to. */
typedef enum orbit_channel {
    ORBIT_CHANNEL_CONSOLE = 1,
    ORBIT_CHANNEL_ARCHIVE = 2,
    ORBIT_CHANNEL_DOWNLINK = 4
} orbit_channel;

#endif
