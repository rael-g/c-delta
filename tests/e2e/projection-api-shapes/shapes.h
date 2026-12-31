#ifndef SHAPES_H
#define SHAPES_H

enum sh_status { SH_OK = 0, SH_FAIL = 1 };

typedef struct sh_box {
    int w;
    int h;
} sh_box;

typedef struct sh_list {
    const int* items;
    unsigned long count;
    int on;
} sh_list;

typedef struct sh_stream {
    long position;
    int (*step)(struct sh_stream* self, int count);
    void* (*data)(struct sh_stream* self, int id);
} sh_stream;

typedef void (*sh_visit)(const sh_box* box, sh_stream* stream, void* user);

typedef struct sh_node {
    int (*value)(struct sh_node* self);
    enum sh_status (*child)(struct sh_node* self, struct sh_node** out_child);
} sh_node;

static const sh_box sh_boxes[2] = { { 1, 2 }, { 3, 4 } };

static inline int sh_scale(int base, float weight)
{
    return (int)((float)base * weight);
}

static inline int sh_area(const sh_box* box)
{
    return box->w * box->h;
}

static inline enum sh_status sh_make(sh_box* out_box)
{
    out_box->w = 3;
    out_box->h = 4;
    return SH_OK;
}

static inline int sh_advance(sh_stream* self, int count)
{
    self->position += count;
    return (int)self->position;
}

static inline void* sh_data(sh_stream* self, int id)
{
    static int cells[4];
    return id < 4 ? &cells[id] : 0;
}

static inline void sh_open(sh_stream* stream)
{
    stream->position = 10;
    stream->step = sh_advance;
    stream->data = sh_data;
}

static inline void* sh_cell(int id)
{
    static int cells[4];
    return id < 4 ? &cells[id] : 0;
}

static inline void sh_poke(int id, const void* value)
{
    *(int*)sh_cell(id) = *(const int*)value;
}

static inline void sh_each(sh_visit visit, void* user)
{
    sh_box box = { 2, 5 };
    sh_stream stream;
    sh_open(&stream);
    visit(&box, &stream, user);
}

static inline int sh_node_value(sh_node* self)
{
    (void)self;
    return 9;
}

static inline enum sh_status sh_node_child(sh_node* self, sh_node** out_child)
{
    *out_child = self;
    return SH_OK;
}

static inline sh_node* sh_root(void)
{
    static sh_node root = { sh_node_value, sh_node_child };
    return &root;
}

static inline void sh_say(void (*sink)(const char* message, void* user), void* user)
{
    sink("hello", user);
}

static inline int sh_sum(const sh_list* list)
{
    int total = 0;
    for (unsigned long i = 0; i < list->count; i++)
    {
        total += list->items[i];
    }

    return list->on ? total : -total;
}

static inline int sh_total(const sh_box* boxes, unsigned long count)
{
    int total = 0;
    for (unsigned long i = 0; i < count; i++)
    {
        total += sh_area(&boxes[i]);
    }

    return total;
}

typedef struct sh_ctx {
    int tick;
} sh_ctx;

typedef struct sh_desc {
    const char* name;
    int (*update)(void* user, sh_ctx* ctx, int dt);
    void (*finish)(void* user);
    void* user;
} sh_desc;

static inline int sh_desc_run(const sh_desc* desc, sh_ctx* ctx)
{
    int result = desc->update(desc->user, ctx, 3);
    if (desc->finish)
    {
        desc->finish(desc->user);
    }

    return result;
}

#endif
