typedef struct ke_event { int type; int data[4]; } ke_event;
typedef int (*ke_filter)(void *user, ke_event *event);
typedef int (*ke_sink)(const char *const *names);
typedef struct ke_api {
    int (*handle)(const ke_event *event);
    ke_event *(*pick)(ke_event *events);
} ke_api;

static inline int ke_run(ke_filter filter, ke_event *event) { return filter(0, event); }
static inline int ke_names(ke_sink sink) { return sink(0); }
static inline int ke_handle(const ke_api *api, ke_event *event) { return api->handle(api->pick(event)); }
