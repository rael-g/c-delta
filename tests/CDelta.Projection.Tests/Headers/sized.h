typedef struct sz_head { unsigned int size; int value; } sz_head;
typedef struct sz_frame { unsigned long size; sz_head head; sz_head rows[2]; } sz_frame;
typedef struct sz_desc { int kind; const void* next; unsigned int size; } sz_desc;
typedef struct sz_holder { sz_head head; } sz_holder;
typedef struct sz_many { sz_head* heads; unsigned int count; } sz_many;
typedef struct sz_link { const sz_head* head; } sz_link;
typedef struct sz_odd { float size; } sz_odd;
typedef struct sz_hooked sz_hooked;
struct sz_hooked { unsigned int size; void (*run)(sz_hooked* self); };

void sz_take(const sz_frame* frame);
void sz_copy(sz_head head);
void sz_maybe(const sz_head* head);
void sz_chain(const sz_desc* desc);
sz_head sz_make(void);
const sz_head* sz_peek(void);
void sz_read(sz_head* out);
void sz_edit(sz_head* head);
void sz_poke(sz_head* head);
void sz_drop(sz_head* head);
void sz_sum(const sz_head* heads, unsigned int count);
void sz_wrap(const sz_holder* holder);
void sz_odd_take(const sz_odd* odd);
const sz_hooked* sz_hooked_get(void);
void sz_many_take(const sz_many* many);
void sz_link_take(const sz_link* link);

typedef struct sz_table sz_table;
struct sz_table {
    void (*take)(sz_table* self, const sz_head* head);
    void (*copy)(sz_table* self, sz_head head);
    void (*give)(sz_table* self, sz_head* out);
};
sz_table* sz_table_open(void);
