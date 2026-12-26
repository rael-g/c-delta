struct pt_vec { float x; float y; };
struct pt_vec* pt_origin(void);
const struct pt_vec* pt_unit(void);
struct pt_vec* pt_find(int key);

typedef struct pt_shelf pt_shelf;
struct pt_shelf {
    struct pt_vec* (*at)(pt_shelf* self, int key);
    const struct pt_vec* (*head)(pt_shelf* self);
    int (*weigh)(pt_shelf* self, const struct pt_vec* vec);
    const int* (*items)(pt_shelf* self, unsigned int* count);
    struct pt_vec* (*row)(pt_shelf* self, unsigned int count);
    void (*mapped)(pt_shelf* self, void** data);
    void (*note)(pt_shelf* self, void* data);
    int (*peek)(pt_shelf* self, const void* data);
};
pt_shelf* pt_shelf_open(void);
int pt_weigh(const struct pt_vec* vec);
void pt_buffer(void** data);
void pt_pair(void** data, int* length);
const int* pt_list(unsigned int* count);
float* pt_cells(unsigned int count);
const void* pt_bytes(unsigned int* count);
const int* pt_loose(unsigned int* count);

typedef enum pt_status { PT_OK, PT_BAD } pt_status;
void pt_name(const char** text);
pt_status pt_read(const char** text);

typedef struct pt_sign pt_sign;
struct pt_sign {
    void (*label)(pt_sign* self, const char** text);
};
pt_sign* pt_sign_open(void);
int pt_sum(pt_sign* const* signs, unsigned int count);
void pt_reorder(pt_sign** signs, unsigned int count);
typedef struct pt_wall pt_wall;
struct pt_wall {
    void (*hang)(pt_wall* self, pt_sign* const* signs, int count);
};
pt_wall* pt_wall_open(void);
typedef struct pt_item pt_item;
typedef struct pt_store pt_store;
struct pt_store {
    pt_item* (*take)(pt_store* self, int key);
    pt_status (*open)(pt_store* self, pt_item** item);
    void (*drop)(pt_store* self, pt_item* item);
};
pt_store* pt_store_open(void);
void pt_lend(struct pt_vec** out);
void pt_keep(struct pt_vec** out);
