#include <stddef.h>

enum stream_status { STREAM_OK = 0, STREAM_FAIL = 1 };

typedef struct stream {
    long position;
    int flags;
    enum stream_status (*seek)(struct stream* self, long offset, int whence);
    int (*tell)(const struct stream* self);
    void* (*raw)(struct stream* self);
    int (*plain)(int value);
} stream;

typedef void (*stream_visit)(const stream* item, stream* sink, void* user);

void stream_each(stream_visit visit, void* user);
int stream_position(const stream* source);
