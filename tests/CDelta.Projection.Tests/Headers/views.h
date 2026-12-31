typedef struct vw_item { int key; } vw_item;
typedef struct vw_cell { int key; } vw_cell;
typedef struct vw_both { int key; } vw_both;
typedef struct vw_holder { const vw_item* const* items; unsigned int count; } vw_holder;
typedef enum vw_status { VW_OK, VW_BAD } vw_status;

const vw_item* const* vw_list(unsigned long* count);
const vw_item** vw_first(unsigned int count);
vw_cell* const* vw_cells(unsigned int* count);
const vw_both* const* vw_read_only(unsigned int* count);
vw_both* const* vw_writable(unsigned int* count);
void vw_fill(const vw_item* const** items, unsigned int* count);
void vw_counted(const vw_item* const** items, unsigned int count);
vw_status vw_query(const vw_item* const** items, unsigned int* count);
void vw_take(const vw_item* const* items, unsigned int count);
void vw_array(const vw_item** items, unsigned int count);
void vw_loose(const vw_item* const** items, unsigned int* count);
void vw_hold(const vw_holder* holder);
void vw_each(void (*each)(void* user, const vw_item* const* items, unsigned int count), void* user);

typedef struct vw_table vw_table;
struct vw_table {
    const vw_item* const* (*list)(vw_table* self, unsigned int* count);
    void (*fill)(vw_table* self, const vw_item* const** items, unsigned int* count);
};
vw_table* vw_table_open(void);
