#ifndef PROBE_H
#define PROBE_H

#include <stddef.h>
#include <stdint.h>

#define PR_LIMIT 64
#define PR_MASK 0xFFFFFFFFu

#define PR_IO_OK 0
#define PR_IO_AGAIN 1
#define PR_IO_FAIL (-1)

enum pr_color { PR_COLOR_RED = 0, PR_COLOR_GREEN = 1, PR_COLOR_BLUE = 2 };

enum pr_access {
    PR_ACCESS_NONE = 0,
    PR_ACCESS_READ = 1,
    PR_ACCESS_WRITE = 2,
    PR_ACCESS_ALL = 3
};

enum pr_kind { PR_KIND_PLAIN = 1, PR_KIND_DESC = 2 };

enum pr_status { PR_OK = 0, PR_MORE = 1, PR_BAD = 2, PR_GONE = 3 };

typedef struct pr_vec {
    float x;
    float y;
} pr_vec;

typedef union pr_any {
    int32_t number;
    float real;
} pr_any;

typedef struct pr_item {
    const char* name;
    const char* note;
    const int32_t* values;
    size_t value_count;
    int enabled;
    int secret;
    enum pr_color color;
    int access;
    int32_t slots[4];
    int32_t (*score)(int32_t value);
    pr_any any;
} pr_item;

typedef struct pr_bits {
    int low : 3;
    int high : 5;
} pr_bits;

typedef struct pr_blob {
    void* data;
} pr_blob;

typedef struct pr_box pr_box;

typedef struct pr_counter pr_counter;

typedef struct pr_name pr_name;

typedef struct pr_ref {
    int32_t value;
    void (*release)(int32_t value);
} pr_ref;

enum pr_status pr_box_open(int32_t value, pr_box** out_box);
enum pr_status pr_box_close(pr_box* box);
int32_t pr_box_value(const pr_box* box);
void pr_box_take(pr_box* box);
int pr_box_live(void);
int pr_box_sum(const pr_box* first, const pr_box* second);

pr_counter* pr_counter_new(int32_t start);
void pr_counter_free(pr_counter* counter);
int32_t pr_counter_next(pr_counter* counter);
pr_name* pr_name_find(int32_t id);
void pr_name_free(pr_name* name);
const char* pr_name_text(const pr_name* name);

pr_ref pr_ref_make(int32_t value);
int pr_ref_live(void);

int32_t pr_item_total(const pr_item* item);
void pr_item_fill(pr_item* item);
const char* pr_item_label(const pr_item* item);
int32_t pr_bits_low(const pr_bits* bits);

const char* pr_greeting(void);
const char* pr_missing(int present);
size_t pr_text_length(const char* text);
size_t pr_text_bytes(const char* bytes, size_t length);
size_t pr_join_names(const char* const* names, size_t count, uint8_t* out, size_t capacity);
int pr_is_even(int value);
enum pr_color pr_mix(enum pr_color first, enum pr_color second);
int pr_allows(int access, int wanted);

void pr_scale(const float* source, float* target, size_t count, float factor);
size_t pr_fill(uint8_t* data, size_t* length);
void pr_split(const int32_t* source, size_t count, int32_t* evens, size_t capacity, size_t* written);
void pr_bump(int32_t* value);
void pr_divide(int32_t value, int32_t divisor, int32_t* quotient, int32_t* remainder);

enum pr_status pr_step(int32_t count, int32_t* total);
int pr_io(int32_t mode);
enum pr_status pr_check(int32_t value);

typedef int (*pr_visit)(int32_t value, void* user);
typedef void (*pr_log)(const char* message, void* user);

int32_t pr_each(int32_t count, pr_visit visit, void* user);
void pr_say(pr_log log, void* user);
void pr_list(void (*sink)(void* user, int count, const char* const* names), void* user);
void pr_visit_vec(void (*visit)(pr_vec* vec, void* user), void* user);

typedef struct pr_header {
    enum pr_kind kind;
    const void* next;
} pr_header;

typedef struct pr_desc {
    enum pr_kind kind;
    const void* next;
    int32_t size;
} pr_desc;

int32_t pr_desc_size(const pr_desc* desc);
float pr_vec_length(const pr_vec* vec);
int32_t pr_weigh(const void* value, size_t size);
void* pr_slot(int32_t id);
int32_t pr_default(int32_t value, int32_t factor);

enum pr_status pr_colors(uint32_t* count, enum pr_color* colors);
void pr_primes_list(uint32_t* count, int32_t* primes);

typedef struct pr_shape pr_shape;

struct pr_shape {
    int32_t (*area)(pr_shape* self);
    enum pr_status (*resize)(pr_shape* self, int32_t factor, int32_t* area);
    int32_t (*describe)(pr_shape* self, const char* label);
    size_t size;
};

pr_shape* pr_shape_native(void);
int32_t pr_shape_drive(pr_shape* shape);

typedef struct pr_sink_table {
    void (*put)(void* context, int32_t value, int urgent);
    int32_t (*flush)(void* context);
} pr_sink_table;

const pr_sink_table* pr_sink_native(void);
void* pr_sink_native_context(void);
int32_t pr_sink_native_sum(void);
int32_t pr_sink_run(const pr_sink_table* table, void* context, int32_t count);

typedef struct pr_source_table {
    int32_t (*read)(void* object);
    int32_t (*rewind)(void* object);
} pr_source_table;

typedef struct pr_source {
    const pr_source_table* table;
} pr_source;

pr_source* pr_source_open(void);
int32_t pr_source_drain(pr_source* reader);

typedef struct pr_logger {
    void* ctx;
    void (*write)(void* ctx, int32_t value);
    int32_t (*flush)(void* ctx);
} pr_logger;

pr_logger* pr_logger_native(void);
int32_t pr_logger_native_sum(void);
int32_t pr_logger_drive(pr_logger* logger);

typedef struct pr_holder {
    pr_shape* shape;
    int32_t tag;
} pr_holder;

void pr_holder_make(pr_holder* made);

typedef struct pr_stream {
    int64_t position;
    int32_t (*advance)(struct pr_stream* self, int32_t count);
} pr_stream;

void pr_stream_open(pr_stream* stream);

typedef struct pr_node_ctx {
    int32_t tick;
} pr_node_ctx;

typedef struct pr_node {
    const char* name;
    int32_t (*update)(void* user, pr_node_ctx* ctx, int32_t dt);
    void (*finish)(void* user);
    void* user;
} pr_node;

int32_t pr_node_run(const pr_node* node, pr_node_ctx* ctx);
void pr_node_blank(pr_node* node);

typedef struct pr_handler {
    const char* signal;
    void (*on)(void* user, int32_t value);
} pr_handler;

typedef struct pr_group {
    const char* name;
    void* user;
    const pr_handler* handlers;
    int32_t handler_count;
    int32_t (*boot)(void* user);
} pr_group;

int32_t pr_group_emit(const pr_group* group, int32_t value);

void* pr_registry_get(const char* name);
void pr_registry_put(const char* name, void* table);
enum pr_status pr_registry_find(const char* name, void** out);

typedef struct pr_hub pr_hub;
typedef void (*pr_hook)(int32_t value, void* user);
typedef int32_t (*pr_watch)(int32_t value, void* user);

pr_hub* pr_hub_new(void);
void pr_hub_free(pr_hub* hub);
void pr_hub_on(pr_hub* hub, pr_hook hook, void* user);
void pr_hub_emit(pr_hub* hub, int32_t value);
void pr_watch_set(int32_t slot, pr_watch watch, void* user);
void pr_watch_clear(int32_t slot);
void pr_defer(pr_watch watch, void* user, int32_t size);
int32_t pr_defer_run(int32_t value);
void pr_set_log(pr_watch watch, void* user);
int32_t pr_log_value(int32_t value);
int32_t pr_watch_fire(int32_t slot, int32_t value);

typedef struct pr_palette {
    const enum pr_color* colors;
    size_t count;
} pr_palette;

typedef struct pr_tinter pr_tinter;

struct pr_tinter {
    int32_t (*tint)(pr_tinter* self, const enum pr_color* colors, size_t count);
};

void pr_paint(const enum pr_color* source, enum pr_color* target, size_t count);
int32_t pr_palette_sum(const pr_palette* palette);
int32_t pr_tint_drive(pr_tinter* tinter);

typedef struct pr_teller pr_teller;

struct pr_teller {
    void (*tell)(pr_teller* self, pr_log log, void* user);
    void (*hear)(pr_teller* self, void (*listen)(const char* word, void* user), void* user);
};

pr_teller* pr_teller_native(void);

void pr_relay(pr_log fn, void* user);

enum pr_job_state { PR_JOB_DONE = 0, PR_JOB_CANCELLED = 1 };

typedef void (*pr_done)(enum pr_job_state state, void* user);
typedef void (*pr_body)(int32_t item, void* user);

enum pr_status pr_submit(int32_t job, pr_done done, void* user);
void pr_job_cancel(int32_t job);
void pr_jobs_run(void);
void pr_for_each(int32_t count, pr_body body, pr_done done, void* user);
void pr_jobs_wait(void);

typedef struct pr_pool pr_pool;

struct pr_pool {
    enum pr_status (*submit)(pr_pool* self, int32_t job, pr_done done, void* user);
    void (*for_each)(pr_pool* self, int32_t count, pr_body body, pr_done done, void* user);
};

pr_pool* pr_pool_native(void);

typedef struct pr_vault pr_vault;

struct pr_vault {
    pr_vec* (*at)(pr_vault* self, int32_t index);
    const pr_vec* (*first)(pr_vault* self);
    int32_t (*weigh)(pr_vault* self, const pr_vec* vec);
    const int32_t* (*ids)(pr_vault* self, uint32_t* count);
    pr_vec* (*cells)(pr_vault* self, int32_t count);
    void (*poke)(pr_vault* self, void* data);
    int32_t (*peek)(pr_vault* self, const void* data);
};

pr_vault* pr_vault_native(void);
int32_t pr_vault_drive(pr_vault* vault);
pr_vec* pr_vec_origin(void);
const pr_vec* pr_vec_unit(void);
pr_vec* pr_vec_find(int32_t id);
int32_t pr_vec_sum(const pr_vec* vec);
int32_t pr_vault_weigh(pr_vault* vault);
int32_t pr_vault_total(pr_vault* vault);
int32_t pr_vault_touch(pr_vault* vault);
const int32_t* pr_vault_marks(uint32_t* count);
const void* pr_vault_blob(uint32_t* count);
pr_vec* pr_vault_row(uint32_t count);
void pr_vault_lend(void** data);
enum pr_status pr_vault_borrow(int32_t id, void** data);

typedef struct pr_lender pr_lender;

struct pr_lender {
    void (*lend)(pr_lender* self, void** data);
    enum pr_status (*borrow)(pr_lender* self, int32_t id, void** data);
};

pr_lender* pr_lender_native(void);
int32_t pr_lender_read(pr_lender* lender);
int32_t pr_vault_sum(pr_vault* const* vaults, uint32_t count);

typedef struct pr_gallery pr_gallery;
typedef struct pr_badge pr_badge;

struct pr_gallery {
    int32_t (*sum)(pr_gallery* self, pr_vault* const* vaults, uint32_t count);
    pr_badge* (*take)(pr_gallery* self);
    void (*drop)(pr_gallery* self, pr_badge* badge);
    const int32_t* (*ids)(pr_gallery* self, uint32_t* count);
    pr_vec* (*first)(pr_gallery* self);
    void (*lend)(pr_gallery* self, void** data);
};

pr_gallery* pr_gallery_native(void);
int32_t pr_gallery_drive(pr_gallery* gallery);
int32_t pr_gallery_use(pr_gallery* gallery);
int32_t pr_badges_out(void);

typedef struct pr_stall pr_stall;
typedef struct pr_stamp pr_stamp;

struct pr_stall {
    pr_stamp* (*take)(pr_stall* self);
    void (*drop)(pr_stall* self, pr_stamp* stamp);
    const int32_t* (*ids)(pr_stall* self, uint32_t* count);
    pr_vec* (*first)(pr_stall* self);
    void (*lend)(pr_stall* self, void** data);
};

pr_stall* pr_stall_native(void);
int32_t pr_stall_use(pr_stall* stall);
int32_t pr_stamps_out(void);

typedef struct pr_gaps pr_gaps;
typedef struct pr_relic pr_relic;

struct pr_gaps {
    pr_vec* (*spare)(pr_gaps* self);
    pr_relic* (*extra)(pr_gaps* self);
    void (*drop)(pr_gaps* self, pr_relic* relic);
    pr_stall* (*next)(pr_gaps* self);
    void (*lend)(pr_gaps* self, void** data);
    enum pr_status (*find)(pr_gaps* self, pr_relic** found);
};

pr_gaps* pr_gaps_native(void);
void pr_vault_name(const char** name);
enum pr_status pr_vault_title(int32_t id, const char** title);

typedef struct pr_depot pr_depot;

typedef struct pr_ticket pr_ticket;
typedef struct pr_coin pr_coin;

struct pr_depot {
    void (*label)(pr_depot* self, const char** label);
    pr_ticket* (*take)(pr_depot* self);
    void (*drop)(pr_depot* self, pr_ticket* ticket);
    enum pr_status (*mint)(pr_depot* self, pr_coin** coin);
    enum pr_status (*melt)(pr_depot* self, pr_coin* coin);
};

pr_depot* pr_depot_native(void);
int32_t pr_depot_lent(void);

typedef struct pr_t {
    int32_t value;
} pr_t;

int32_t pr_t_read(const pr_t* source);

int pr_format(char* buffer, size_t size, const char* format, ...);
void pr_keep(pr_vec* vec);
int pr_hidden_call(void);
int32_t pr_dup_first(void);
int32_t pr_dup_second(void);
int32_t* pr_raw_cursor(void);

extern int32_t pr_global_counter;
#define PR_GLOBAL_COUNTER (&pr_global_counter)
#define PR_NO_DATA ((void*)-1)

static const int32_t pr_primes[4] = { 2, 3, 5, 7 };

static inline int32_t pr_square(int32_t value)
{
    return value * value;
}

typedef struct pr_sized {
    uint32_t size;
    int32_t value;
} pr_sized;

typedef struct pr_sheet {
    size_t bytes;
    pr_sized one;
    pr_sized two[2];
} pr_sheet;

int32_t pr_sheet_sum(const pr_sheet* sheet);
int32_t pr_sized_value(pr_sized sized);
int32_t pr_sized_or(const pr_sized* sized);
pr_sized pr_sized_given(void);
void pr_sized_write(pr_sized* out);
void pr_sized_edit(pr_sized* sized);
int32_t pr_sized_total(const pr_sized* sized, uint32_t count);

typedef struct pr_row {
    int32_t key;
} pr_row;

typedef struct pr_peg {
    int32_t key;
} pr_peg;

const pr_row* const* pr_row_list(uint32_t* count);
const pr_row* const* pr_row_first(uint32_t count);
const pr_row* const* pr_row_none(uint32_t* count);
void pr_row_fill(const pr_row* const** rows, size_t* count);
enum pr_status pr_row_query(int32_t fail, const pr_row* const** rows, uint32_t* count);
pr_peg* const* pr_peg_list(uint32_t* count);
int32_t pr_row_take(const pr_row* const* rows, uint32_t count);
pr_row* const* pr_row_writable(uint32_t* count);

typedef struct pr_grown {
    unsigned long size;
    int32_t first;
    int32_t second;
} pr_grown;

typedef struct pr_nest {
    unsigned long size;
    pr_grown inner;
    pr_grown pair[2];
    int32_t tail;
} pr_nest;

typedef struct pr_hold {
    pr_grown inner;
    int32_t tail;
} pr_hold;

typedef struct pr_grower pr_grower;

struct pr_grower {
    void (*fill)(pr_grower* self, pr_grown* out);
    enum pr_status (*query)(pr_grower* self, int32_t fail, pr_grown* out);
    void (*nest)(pr_grower* self, pr_nest* out);
    void (*hold)(pr_grower* self, pr_hold* out);
    pr_grown (*make)(pr_grower* self);
    pr_hold (*held)(pr_grower* self);
};

int32_t pr_grower_drive(pr_grower* grower);

typedef void (*pr_grown_fill)(void* user, pr_grown* out);
int32_t pr_grown_visit(pr_grown_fill fill, void* user);
int32_t pr_grown_visited(void);
int32_t pr_nest_drive(pr_grower* grower);
typedef pr_grown (*pr_grown_give)(void* user);
int32_t pr_grown_take(pr_grown_give give, void* user);
int32_t pr_make_drive(pr_grower* grower);

#endif
