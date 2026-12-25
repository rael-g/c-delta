const int* views_list(unsigned int* count);

struct views_item;

typedef struct views_table {
    const int* (*items)(struct views_table* self, unsigned int* count);
    struct views_item* (*take)(struct views_table* self);
    void (*drop)(struct views_table* self, struct views_item* item);
} views_table;
