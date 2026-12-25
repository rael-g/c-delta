const int* views_list(unsigned int* count);

typedef struct views_table {
    const int* (*items)(struct views_table* self, unsigned int* count);
} views_table;
